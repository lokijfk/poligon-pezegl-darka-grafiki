using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Dziennik jednej operacji. Po zamknięciu okna galeria otrzymuje wyłącznie niecofnięte zmiany.</summary>
internal sealed class TransferSession(string[] paths, string target, bool copy, bool folders, string[] extensions,
    bool showProgress = true, int threshold = 2)
{
    internal sealed record Entry(string Source, string Destination, bool Folder)
    {
        internal (string Path, long Size, DateTime Modified)[]? State { get; set; }
    }

    internal bool Copy => copy;
    internal string Target => target;
    internal List<Entry> Changes { get; } = [];
    internal List<string> Errors { get; } = [];
    internal bool Interactive { get; } = showProgress && (paths.Length >= threshold || folders && paths.Any(Directory.Exists));

    /// <summary>Przerywa pracę między plikami. Błąd jednego elementu nie zatrzymuje pozostałych.</summary>
    internal void Run(bool undo, CancellationToken token, Action<string, double> report)
    {
        Errors.Clear();
        int total = undo ? Changes.Count : paths.Length;
        for (int i = 0; i < total; i++)
        {
            token.ThrowIfCancellationRequested();
            var entry = undo ? Changes[total - i - 1] : null;
            string source = entry?.Destination ?? paths[i];
            report(source, 100d * i / total);
            token.ThrowIfCancellationRequested();
            void Progress(string file, int done, int count) => report(file, 100d * (i + (double)done / count) / total);
            try
            {
                if (entry != null)
                {
                    Restore(entry, token, Progress);
                    Changes.RemoveAt(total - i - 1);
                }
                else
                {
                    bool folder = folders && Directory.Exists(source);
                    string? destination;
                    if (folder)
                    {
                        destination = Path.Combine(target, Path.GetFileName(Path.TrimEndingDirectorySeparator(source)));
                        SafeFiles.TransferDirectory(source, destination, copy, token, Progress);
                    }
                    else destination = FileOperationService.TransferImage(source, target, copy, extensions);
                    if (destination == null) continue;
                    var change = new Entry(source, destination, folder);
                    Changes.Add(change);
                    if (Interactive) change.State = Inspect(change, CancellationToken.None);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Errors.Add($"{source} — {ex.Message}"); }
        }
        report("", 100);
    }

    private static (string Path, long Size, DateTime Modified)[] Inspect(Entry entry, CancellationToken token)
    {
        // Po usunięciu konfliktu data katalogu może być inna, mimo identycznego drzewa.
        if (entry.Folder) return SafeFiles.Snapshot(entry.Destination, token)
            .Select(p => (p.Path, p.Size, p.Size < 0 ? default : p.Modified)).ToArray();
        var file = new FileInfo(entry.Destination);
        if (file.LinkTarget != null) throw new IOException(Txt.Get("Message.OperationsOnLinksAreNotAllowed", file.FullName));
        return [(file.FullName, file.Length, file.LastWriteTimeUtc)];
    }

    /// <summary>Nie zastępuje zajętej ścieżki. Przed usunięciem kopii porównuje także jej zawartość z oryginałem.</summary>
    private void Restore(Entry item, CancellationToken token, Action<string, int, int> progress)
    {
        if (item.State == null || !item.State.SequenceEqual(Inspect(item, token)))
            throw new IOException(Txt.Get("Message.TransferChanged"));
        if (!copy)
        {
            if (item.Folder) SafeFiles.TransferDirectory(item.Destination, item.Source, false, token, progress);
            else File.Move(item.Destination, item.Source);
            return;
        }

        for (int i = 0; i < item.State.Length; i++)
        {
            var part = item.State[i];
            progress(part.Path, i, item.State.Length);
            token.ThrowIfCancellationRequested();
            string original = item.Folder ? Path.GetFullPath(Path.GetRelativePath(item.Destination, part.Path), item.Source) : item.Source;
            if (part.Size < 0 ? !Directory.Exists(original) : !Identical(original, part.Path, token))
                throw new IOException(Txt.Get("Message.TransferChanged"));
        }
        if (!item.State.SequenceEqual(Inspect(item, token))) throw new IOException(Txt.Get("Message.TransferChanged"));
        token.ThrowIfCancellationRequested();
        // Po sprawdzeniu całego katalogu kończymy bieżący element bez przerywania w połowie.
        foreach (var part in item.State.Reverse())
        {
            if (part.Size < 0) Directory.Delete(part.Path);
            else File.Delete(part.Path);
        }
    }

    private static bool Identical(string source, string destination, CancellationToken token)
    {
        using var a = File.OpenRead(source);
        using var b = File.OpenRead(destination);
        if (a.Length != b.Length) return false;
        Span<byte> left = stackalloc byte[8192];
        Span<byte> right = stackalloc byte[8192];
        int n;
        while ((n = a.Read(left)) != 0)
        {
            token.ThrowIfCancellationRequested();
            b.ReadExactly(right[..n]);
            if (!left[..n].SequenceEqual(right[..n])) return false;
        }
        return true;
    }
}
