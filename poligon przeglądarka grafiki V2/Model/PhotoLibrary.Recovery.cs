using System.IO;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Nieobecny plik i możliwe nowe lokalizacje znalezione po nazwie.</summary>
internal sealed record MissingPhoto(string Original, string[] Candidates);

internal sealed partial class PhotoLibrary
{
    internal string BackupFolder => Path.Combine(Path.GetDirectoryName(path)!, "Kopie");
    internal string PreviousPath => Path.Combine(BackupFolder, "biblioteka-poprzednia.json");

    private string SnapshotPath(string reason) =>
        Path.Combine(BackupFolder, $"biblioteka-{reason}-{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.json");

    private FileStream LockLibrary()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    /// <summary>Kopiuje oryginalne bajty, także gdy przywracamy bibliotekę po uszkodzeniu JSON.</summary>
    private void BackupCurrent(string target, bool overwrite)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        using var source = File.OpenRead(path);
        SafeFiles.Write(target, output => source.CopyTo(output), overwrite);
    }

    /// <summary>Eksportuje sprawdzoną kopię do nowego pliku bez możliwości nadpisania innych danych.</summary>
    internal void Export(string target)
    {
        using var guard = LockLibrary();
        _ = ReadFile(path);
        BackupCurrent(target, false);
    }

    /// <summary>Sprawdza kopię przed zapisem i zabezpiecza zastępowany stan niezależnie od kopii rotacyjnej.</summary>
    internal string? Restore(string source)
    {
        if (Names.Equals(Path.GetFullPath(source), Path.GetFullPath(path)))
            throw new IOException("Wybierz kopię, a nie bieżącą bibliotekę.");
        using var guard = LockLibrary();
        var restored = ReadFile(source);
        string? backup = null;
        if (File.Exists(path))
        {
            backup = SnapshotPath("przed-przywroceniem");
            BackupCurrent(backup, false);
        }
        Commit(restored);
        return backup;
    }

    /// <summary>Brak dostępu nie jest dowodem przeniesienia zdjęcia.</summary>
    private static bool Missing(string file)
    {
        try { _ = File.GetAttributes(file); return false; }
        catch (FileNotFoundException) { return true; }
        catch (DirectoryNotFoundException) { return true; }
    }

    /// <summary>Przeszukuje wyłącznie wskazane drzewo, bez wchodzenia w dowiązania i wykluczone katalogi.</summary>
    internal MissingPhoto[] Locate(string root, BrowsingFilter filter, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var snapshot = Read();
        var missing = new List<string>();
        var candidates = new Dictionary<string, List<string>>(Names);
        int inaccessible = 0;
        foreach (var original in snapshot.Photos.Keys)
        {
            token.ThrowIfCancellationRequested();
            try { if (!Missing(original)) continue; }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                inaccessible++;
                continue;
            }
            missing.Add(original);
            candidates.TryAdd(Path.GetFileName(original), []);
        }
        if (missing.Count == 0 && inaccessible > 0)
            throw new IOException($"Nie udało się sprawdzić części ścieżek ({inaccessible}). Sprawdź dostęp do dysku.");
        if (missing.Count == 0) return [];
        var pending = new Stack<string>();
        pending.Push(root);
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        while (pending.TryPop(out string? folder))
        {
            token.ThrowIfCancellationRequested();
            if (!filter.AllowsFolder(folder)) continue;
            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options))
            {
                token.ThrowIfCancellationRequested();
                if (entry is DirectoryInfo) pending.Push(entry.FullName);
                else if (candidates.TryGetValue(entry.Name, out var matches) && filter.AllowsFile(entry.FullName)
                         && !snapshot.Photos.ContainsKey(entry.FullName))
                    matches.Add(entry.FullName);
            }
        }
        // Wiele katalogów aparatu może zawierać IMG_0001.jpg. Współdzielimy listę dopasowań.
        var sorted = candidates.ToDictionary(pair => pair.Key, pair => pair.Value.Order(Names).ToArray(), Names);
        return missing.Order(Names).Select(old => new MissingPhoto(old, sorted[Path.GetFileName(old)])).ToArray();
    }

    /// <summary>Sprawdza ponownie wszystkie ścieżki pod blokadą i zapisuje całą zatwierdzoną grupę albo żadną.</summary>
    internal void Repair(IReadOnlyList<(string From, string To)> links)
    {
        if (links.Count == 0) throw new ArgumentException("Zaznacz powiązania do naprawy.");
        Change(next =>
        {
            foreach (var (from, to) in links)
            {
                if (!next.Photos.TryGetValue(from, out var labels) || !Missing(from))
                    throw new IOException($"Pierwotna ścieżka zmieniła się. Ponów wyszukiwanie.\n{from}");
                if (!Path.IsPathFullyQualified(to) || !File.Exists(to) ||
                    File.GetAttributes(to).HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException($"Nie można użyć wskazanego pliku.\n{to}");
                string target = Path.GetFullPath(to);
                if (!next.Photos.TryAdd(target, labels))
                    throw new IOException($"Zdjęcie ma już oznaczenia lub zostało wybrane dwukrotnie.\n{target}");
                next.Photos.Remove(from);
            }
        }, repair: true);
    }
}
