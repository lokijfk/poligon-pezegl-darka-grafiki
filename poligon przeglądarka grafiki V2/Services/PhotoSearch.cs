using poligon_pezeglądarka_grafiki.Model;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Niezmienne kryteria pojedynczego odczytu. Wymiary dotyczą pikseli zapisanych w pliku.</summary>
internal sealed record SearchCriteria(string Name = "", bool Recursive = false, bool Duplicates = false,
    DateTime? From = null, DateTime? To = null, long? MinBytes = null, long? MaxBytes = null,
    int? MinWidth = null, int? MaxWidth = null, int? MinHeight = null, int? MaxHeight = null,
    VisualQuery? Similar = null);

/// <summary>Pełny wynik przed stronicowaniem i numery grup plików o tej samej zawartości.</summary>
internal sealed record SearchResult(FileInfo[] Files, Dictionary<string, int> Groups, int Skipped,
    Dictionary<string, int>? Scores = null, string? Original = null)
{
    internal string SimilarityBadge(string path) => path == Original ? Txt.Get("Message.Reference") :
        Scores != null && Scores.TryGetValue(path, out int score) ? $"{score}%" : "";
}

/// <summary>Przeszukuje katalog bez modyfikowania drzewa, plików i trwałych ustawień.</summary>
internal static class PhotoSearch
{
    /// <summary>Pomija nieczytelne elementy i dowiązania katalogów, aby uniknąć cykli.</summary>
    internal static SearchResult Find(string root, BrowsingFilter filter, SearchCriteria query,
        string sort, string direction, CancellationToken token, string[]? paths = null, bool autoRotate = true,
        IProgress<(int Done, int Total)>? progress = null)
    {
        token.ThrowIfCancellationRequested();
        var pending = new Stack<DirectoryInfo>();
        if (paths == null && filter.AllowsFolder(root)) pending.Push(new(root));
        int skipped = 0;
        var matches = new List<FileInfo>();
        void Consider(FileInfo file)
        {
            if (!filter.AllowsFile(file.FullName)) return;
            try
            {
                if (!file.Exists) skipped++;
                else if (Matches(file, query)) matches.Add(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                or ArgumentException or FormatException or InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                skipped++;
            }
        }
        if (paths != null)
        {
            foreach (string path in paths)
            {
                token.ThrowIfCancellationRequested();
                if (Path.GetDirectoryName(path) is string directory && filter.AllowsFolder(directory))
                    Consider(new FileInfo(path));
            }
        }
        while (pending.TryPop(out var folder))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                foreach (var item in folder.EnumerateFileSystemInfos())
                {
                    token.ThrowIfCancellationRequested();
                    if (item is DirectoryInfo child)
                    {
                        if (query.Recursive && (child.Attributes & FileAttributes.ReparsePoint) == 0 &&
                            filter.AllowsFolder(child.FullName) && BrokerFile.AtrDir(child.FullName)) pending.Push(child);
                        continue;
                    }
                    if (item is FileInfo file) Consider(file);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
        }

        var sorted = BrokerFile.SortGallery(matches, sort, direction, token);
        if (query.Similar != null)
            return VisualSimilarity.Rank(sorted, query.Similar, autoRotate, skipped, token, progress);
        var groups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (!query.Duplicates) return new(sorted, groups, skipped);

        // Tylko pliki o powtarzającym się rozmiarze wymagają odczytu całej zawartości.
        var sizes = sorted.CountBy(file => file.Length).ToDictionary();
        var byHash = new Dictionary<string, List<FileInfo>>();
        var buffer = new byte[128 * 1024];
        foreach (var file in sorted)
        {
            token.ThrowIfCancellationRequested();
            if (sizes[file.Length] < 2) continue;
            try
            {
                using var input = file.OpenRead();
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                int read;
                while ((read = input.Read(buffer)) != 0)
                {
                    token.ThrowIfCancellationRequested();
                    hash.AppendData(buffer, 0, read);
                }
                var key = Convert.ToHexString(hash.GetHashAndReset());
                if (!byHash.TryGetValue(key, out var group)) byHash[key] = group = [];
                group.Add(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
        }
        var duplicates = new List<FileInfo>();
        int number = 0;
        foreach (var group in byHash.Values.Where(g => g.Count > 1))
        {
            number++;
            foreach (var file in group) groups[file.FullName] = number;
            duplicates.AddRange(group);
        }
        return new(duplicates.ToArray(), groups, skipped);
    }

    /// <summary>Sprawdza tanie warunki przed ewentualnym odczytaniem nagłówka zdjęcia.</summary>
    private static bool Matches(FileInfo file, SearchCriteria q)
    {
        if (!file.Name.Contains(q.Name, StringComparison.OrdinalIgnoreCase) ||
            file.Length < q.MinBytes || file.Length > q.MaxBytes ||
            file.LastWriteTime.Date < q.From || file.LastWriteTime.Date > q.To) return false;
        if (q.MinWidth == null && q.MaxWidth == null && q.MinHeight == null && q.MaxHeight == null) return true;
        using var input = file.OpenRead();
        var frame = BitmapDecoder.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        return !(frame.PixelWidth < q.MinWidth || frame.PixelWidth > q.MaxWidth ||
                 frame.PixelHeight < q.MinHeight || frame.PixelHeight > q.MaxHeight);
    }
}
