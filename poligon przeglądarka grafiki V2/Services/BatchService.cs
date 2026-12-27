using poligon_pezeglądarka_grafiki.Model;
using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Zmiana nazw w miejscu albo eksport nowych plików do wybranego katalogu.</summary>
internal abstract record BatchOptions;
internal sealed record RenameOptions(string Prefix, int Start) : BatchOptions;
internal sealed record ExportOptions(string Folder, bool Jpeg, int? LongEdge, int Quality, bool PreserveExif) : BatchOptions;

/// <summary>Ścieżki zaakceptowane w podglądzie oraz stan źródła przed wykonaniem.</summary>
internal sealed record BatchItem(string Source, string Target, long Size, DateTime Modified);
internal sealed record BatchPlan(BatchOptions Options, BatchItem[] Items);
internal sealed record BatchUpdate(int Index, string Status);
internal sealed record BatchResult(int Successful, int Failed, int Remaining);

/// <summary>Planuje i przetwarza zaznaczone zdjęcia pojedynczo, bez podmiany istniejących plików.</summary>
internal static class BatchService
{
    /// <summary>Ustala nazwy przed pierwszą zmianą na dysku, również dla plików z różnych podkatalogów.</summary>
    internal static BatchPlan Prepare(string[] sources, BatchOptions options, CancellationToken token)
    {
        if (sources.Length == 0) throw new ArgumentException("Zaznacz zdjęcia w galerii.");
        if (options is RenameOptions rename)
        {
            if (string.IsNullOrWhiteSpace(rename.Prefix) || rename.Prefix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                rename.Prefix.Contains('.') || rename.Prefix != rename.Prefix.Trim())
                throw new ArgumentException("Podaj początek nazwy bez kropek, ścieżki i skrajnych spacji.");
            if (rename.Start < 0 || (long)rename.Start + sources.Length - 1 > int.MaxValue)
                throw new ArgumentException("Nieprawidłowy zakres numeracji.");
        }
        if (options is ExportOptions export)
        {
            if (!Path.IsPathFullyQualified(export.Folder) || !Directory.Exists(export.Folder))
                throw new ArgumentException("Wybierz istniejący katalog docelowy.");
            if (export.LongEdge is < 1 or > 32768 || export.Quality is < 1 or > 100)
                throw new ArgumentException("Dłuższy bok musi mieć 1–32 768 px, a jakość JPEG 1–100.");
        }
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = new BatchItem[sources.Length];
        for (int i = 0; i < items.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var file = new FileInfo(sources[i]);
            if (!seen.Add(file.FullName)) throw new ArgumentException("Powtórzony plik: " + file.FullName);
            if (!file.Exists) throw new IOException("Brak pliku: " + file.FullName);
            string target;
            if (options is RenameOptions names)
            {
                string name = $"{names.Prefix}_{names.Start + i:D4}{file.Extension}";
                if (name.Length > 255) throw new ArgumentException("Za długa nazwa pliku: " + name);
                target = Path.Combine(file.DirectoryName!, name);
                if (Path.Exists(target) || !reserved.Add(target))
                    throw new IOException($"Nazwa zajęta: {target}. Zmień początek nazwy lub numer startowy.");
            }
            else
            {
                var destination = (ExportOptions)options;
                string stem = Path.GetFileNameWithoutExtension(file.Name);
                string extension = destination.Jpeg ? ".jpg" : ".png";
                target = Path.Combine(destination.Folder, stem + extension);
                for (int n = 1; Path.Exists(target) || !reserved.Add(target); n++)
                {
                    token.ThrowIfCancellationRequested();
                    target = Path.Combine(destination.Folder, $"{stem} ({n}){extension}");
                }
                if (Path.GetFileName(target).Length > 255) throw new ArgumentException("Za długa nazwa: " + target);
            }
            items[i] = new(file.FullName, target, file.Length, file.LastWriteTimeUtc);
        }
        return new(options, items);
    }

    /// <summary>Po anulowaniu pozostawia ukończone operacje i nie rozpoczyna następnych.</summary>
    internal static BatchResult Run(BatchPlan plan, IProgress<BatchUpdate> progress, CancellationToken token)
    {
        int successful = 0, failed = 0;
        for (int i = 0; i < plan.Items.Length && !token.IsCancellationRequested; i++)
        {
            var item = plan.Items[i];
            string status;
            try
            {
                var file = new FileInfo(item.Source);
                if (!file.Exists || file.Length != item.Size || file.LastWriteTimeUtc != item.Modified)
                    throw new IOException("Plik zniknął lub zmienił się po przygotowaniu podglądu.");
                token.ThrowIfCancellationRequested();
                if (plan.Options is ExportOptions options) Export(item, options, token);
                else SafeFiles.Rename(item.Source, Path.GetFileName(item.Target), false);
                successful++;
                status = "Gotowe";
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                or ArgumentException or FormatException or InvalidOperationException or OverflowException
                or InvalidDataException or System.Runtime.InteropServices.COMException)
            {
                failed++;
                status = "Błąd: " + ex.Message;
            }
            progress.Report(new(i, status));
        }
        return new(successful, failed, plan.Items.Length - successful - failed);
    }

    /// <summary>Normalizuje orientację i zmniejsza obraz proporcjonalnie, bez powiększania mniejszych zdjęć.</summary>
    private static void Export(BatchItem item, ExportOptions options, CancellationToken token)
    {
        using var input = File.OpenRead(item.Source);
        var exif = ExifBlock.Preview(input, out bool invalid);
        if (invalid && options.PreserveExif)
            throw new InvalidDataException("Uszkodzony EXIF. Możesz wyłączyć jego zachowanie.");
        var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.None, BitmapCacheOption.None);
        if (decoder.Frames.Count != 1) throw new NotSupportedException("Eksport obsługuje tylko obrazy jednoklatkowe.");
        var image = ImageEdits.Orient(decoder.Frames[0], exif?.Orientation ?? 1);
        int width = image.PixelWidth, height = image.PixelHeight;
        if (options.LongEdge is int limit && Math.Max(width, height) > limit)
        {
            double ratio = (double)limit / Math.Max(width, height);
            image = ImageEdits.Scale(image, Math.Max(1, (int)Math.Round(width * ratio)),
                Math.Max(1, (int)Math.Round(height * ratio)));
        }
        token.ThrowIfCancellationRequested();
        SafeFiles.Save(image, item.Target, options.PreserveExif ? exif : null, options.Quality,
            overwrite: false, token: token);
    }
}
