using poligon_pezeglądarka_grafiki.Model;
using System.Diagnostics;
using System.IO;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Odczytuje strukturę katalogów bez zależności od kontrolek WPF.</summary>
internal static class DirectoryService
{
    /// <summary>Liczy pasujące pliki bez zagłębiania się w podkatalogi.</summary>
    /// <param name="path">Ścieżka katalogu źródłowego.</param>
    /// <param name="extensions">Rozszerzenia z kropką, porównywane bez rozróżniania wielkości liter.</param>
    /// <returns>Liczba obrazów w katalogu lub zero, jeśli katalog nie istnieje.</returns>
    internal static int CountFiles(string path, string[] extensions) => CountFiles(path, new BrowsingFilter(extensions));

    /// <summary>Liczy tylko zdjęcia widoczne zgodnie z bieżącymi ustawieniami.</summary>
    internal static int CountFiles(string path, BrowsingFilter filter)
    {
        if (!filter.AllowsFolder(path) || !Directory.Exists(path)) return 0;
        return Directory.EnumerateFiles(path).Count(filter.AllowsFile);
    }

    /// <summary>Buduje drzewo katalogów z lokalnymi licznikami, pomijając dowiązania do podkatalogów.</summary>
    /// <param name="path">Ścieżka katalogu źródłowego.</param>
    /// <param name="extensions">Rozszerzenia z kropką, porównywane bez rozróżniania wielkości liter.</param>
    /// <param name="token">Token anulowania bieżącej operacji.</param>
    /// <returns>Korzeń z podkatalogami i liczbą obrazów w każdym z nich.</returns>
    /// <exception cref="System.OperationCanceledException">Anulowano skanowanie.</exception>
    internal static TreeModel ScanFolder(string path, string[] extensions, CancellationToken token = default) =>
        ScanFolder(path, new BrowsingFilter(extensions), token);

    /// <summary>Pomija wykluczone katalogi przed wejściem do nich, a puste gałęzie po sprawdzeniu potomków.</summary>
    internal static TreeModel ScanFolder(string path, BrowsingFilter filter, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var directory = new DirectoryInfo(path);
        var node = new TreeModel { Name = directory.Name, Path = path };
        if (!filter.AllowsFolder(path)) return node;
        try
        {
            int count = 0;
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if (entry is DirectoryInfo sub)
                {
                    if (!filter.AllowsFolder(sub.FullName) || sub.LinkTarget != null || !BrokerFile.AtrDir(sub.FullName)) continue;
                    var child = ScanFolder(sub.FullName, filter, token);
                    if (filter.Show(child)) node.AddChild(child);
                }
                else if (filter.AllowsFile(entry.FullName))
                    count++;
            }
            node.CountFiles = count;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex.Message);
        }
        return node;
    }
}
