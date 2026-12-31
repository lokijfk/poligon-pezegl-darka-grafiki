using System.IO;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki.Model;
using SharpCompress.Archives;
using SharpCompress.Readers;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Źródło tylko do odczytu. Nazwy z archiwum nigdy nie są ścieżkami zapisu.</summary>
internal sealed class DocumentSource : IAsyncDisposable
{
    internal const string Patterns = "*.zip;*.rar;*.7z;*.pdf";
    private const int MaxEntries = 50000;
    private const int MaxBytes = 128 * 1024 * 1024;
    private readonly SemaphoreSlim gate = new(1);
    private FileStream? file;
    private readonly bool rotate;
    private IArchive? archive;
    private IArchiveEntry[] entries = [];
    private PdfPreview? pdf;
    private bool closed;
    internal string[] Items { get; private set; } = [];

    internal static bool Supports(string path) => Path.GetExtension(path).ToLowerInvariant() is ".zip" or ".rar" or ".7z" or ".pdf";

    private DocumentSource(bool autoRotate) => rotate = autoRotate;

    /// <summary>Indeksuje obrazy także w podkatalogach. Strony PDF są renderowane dopiero po wyborze.</summary>
    internal static Task<DocumentSource> OpenAsync(string path, bool autoRotate, CancellationToken token) => Task.Run(async () =>
    {
        var source = new DocumentSource(autoRotate);
        try
        {
            source.file = File.OpenRead(path);
            if (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                source.pdf = new PdfPreview(source.file);
                if (source.pdf.Count > MaxEntries) throw new InvalidDataException();
                source.Items = Enumerable.Range(1, source.pdf.Count).Select(n => n.ToString()).ToArray();
            }
            else
            {
                var options = new ReaderOptions { LeaveStreamOpen = true, MaxSevenZipEntries = MaxEntries };
                source.archive = ArchiveFactory.OpenArchive(source.file, options);
                var images = new List<IArchiveEntry>();
                int count = 0;
                foreach (var entry in source.archive.Entries)
                {
                    token.ThrowIfCancellationRequested();
                    if (++count > MaxEntries) throw new InvalidDataException();
                    if (entry.IsDirectory || entry.LinkTarget != null || string.IsNullOrEmpty(entry.Key) ||
                        !ImageAssociations.Extensions.Contains(Path.GetExtension(entry.Key), StringComparer.OrdinalIgnoreCase)) continue;
                    images.Add(entry);
                }
                source.entries = images.OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase).ToArray();
                source.Items = source.entries.Select(e => e.Key!.Replace('\\', '/')).ToArray();
            }
            token.ThrowIfCancellationRequested();
            return source;
        }
        catch
        {
            await source.DisposeAsync();
            throw;
        }
    }, token);

    /// <summary>Serializuje odczyty ze wspólnego strumienia przy szybkiej zmianie stron.</summary>
    internal async Task<BitmapSource> ReadAsync(int index, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            ObjectDisposedException.ThrowIf(closed, this);
            if ((uint)index >= Items.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return await Task.Run(() => pdf != null ? pdf.Render(index, token) : Decode(index, token), token);
        }
        finally { gate.Release(); }
    }


    private BitmapSource Decode(int index, CancellationToken token)
    {
        var entry = entries[index];
        if (entry.IsEncrypted || entry.Size is <= 0 or > MaxBytes) throw new InvalidDataException();
        using var data = new MemoryStream();
        if (archive!.IsSolid)
        {
            // Archiwum ciągłe wymaga przejścia przez poprzednie wpisy w kolejności kompresji.
            using var reader = archive.ExtractAllEntries();
            long remaining = 512L * 1024 * 1024;
            while (reader.MoveToNextEntry())
            {
                token.ThrowIfCancellationRequested();
                if (reader.Entry.Size < 0 || reader.Entry.Size > remaining) throw new InvalidDataException();
                remaining -= reader.Entry.Size;
                if (reader.Entry.Key != entry.Key) continue;
                using var input = reader.OpenEntryStream();
                Copy(input, data, token);
                break;
            }
        }
        else
        {
            using var input = entry.OpenEntryStream();
            Copy(input, data, token);
        }
        if (data.Length != entry.Size) throw new InvalidDataException();
        token.ThrowIfCancellationRequested();
        data.Position = 0;
        int orientation = rotate ? ExifBlock.Preview(data, out _)?.Orientation ?? 1 : 1;
        data.Position = 0;
        // Dla dużego obrazu WIC pomniejsza podgląd już na etapie dekodowania.
        int width = 0, height = 0;
        if (ImageReader.Identify(data, entry.Key!) is ".jpg" or ".jpeg" or ".bmp" or ".png" or ".gif" or ".tiff" or ".tif")
        {
            var frame = ImageReader.Info(data, entry.Key!).Frame;
            if ((long)frame.PixelWidth * frame.PixelHeight > 100_000_000) throw new InvalidDataException();
            if (Math.Max(frame.PixelWidth, frame.PixelHeight) > 4096)
            {
                if (frame.PixelWidth >= frame.PixelHeight) width = 4096;
                else height = 4096;
            }
            data.Position = 0;
        }
        token.ThrowIfCancellationRequested();
        var image = ImageReader.Read(data, entry.Key!, out _, width: width, height: height);
        return ImageEdits.Orient(image, orientation);
    }

    private static void Copy(Stream input, Stream output, CancellationToken token)
    {
        byte[] buffer = new byte[81920];
        int read;
        while ((read = input.Read(buffer)) > 0)
        {
            token.ThrowIfCancellationRequested();
            if (output.Length + read > MaxBytes) throw new InvalidDataException();
            output.Write(buffer, 0, read);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (closed) return;
            closed = true;
            pdf?.Dispose();
            archive?.Dispose();
        }
        finally
        {
            file?.Dispose();
            gate.Release();
        }
    }
}
