using System.IO;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Niezmienny zestaw reguł wspólny dla drzewa, galerii i podglądu.</summary>
internal sealed class BrowsingFilter
{
    /// <summary>Rozszerzenia z kropką, niezależne od wielkości liter.</summary>
    private readonly HashSet<string> extensions;
    /// <summary>Pełne ścieżki wykluczonych plików.</summary>
    private readonly HashSet<string> files;
    /// <summary>Prefiksy zakończone separatorem, aby wykluczenie „Kot” nie obejmowało „Koty”.</summary>
    private readonly string[] folders;

    /// <summary>Określa, czy ukrywać gałęzie bez pasujących obrazów.</summary>
    internal bool HideEmpty { get; }

    /// <summary>Tworzy kopię reguł na czas pojedynczego odczytu.</summary>
    internal BrowsingFilter(string[] extensions, string[]? excludedFolders = null,
        string[]? excludedFiles = null, bool hideEmpty = false)
    {
        this.extensions = new(extensions, StringComparer.OrdinalIgnoreCase);
        files = new((excludedFiles ?? []).Select(NormalizePath), StringComparer.OrdinalIgnoreCase);
        folders = (excludedFolders ?? []).Select(WithSeparator).ToArray();
        HideEmpty = hideEmpty;
    }

    /// <summary>Traktuje oba separatory katalogów Windows tak samo w ścieżkach z INI i z dysku.</summary>
    private static string NormalizePath(string path) => path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

    /// <summary>Ujednolica koniec ścieżki, również dla katalogu głównego dysku.</summary>
    private static string WithSeparator(string path)
    {
        path = NormalizePath(path);
        return Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
    }

    /// <summary>Sprawdza katalog wraz ze wszystkimi jego przodkami.</summary>
    internal bool AllowsFolder(string path)
    {
        string prefix = WithSeparator(path);
        return !folders.Any(folder => prefix.StartsWith(folder, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Sprawdza plik w katalogu, który przeszedł już kontrolę wykluczeń.</summary>
    internal bool AllowsFile(string path) => extensions.Contains(Path.GetExtension(path)) && !files.Contains(NormalizePath(path));

    /// <summary>Sprawdza, czy węzeł powinien być widoczny po zeskanowaniu dzieci.</summary>
    internal bool Show(TreeModel node) => AllowsFolder(node.Path) &&
        (!HideEmpty || node.CountFiles > 0 || node.Children.Count > 0);

    /// <summary>Normalizuje listę rozszerzeń i odrzuca wzorce, ścieżki oraz pustą listę.</summary>
    internal static string NormalizeExtensions(string text)
    {
        var entries = text.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.StartsWith('.') ? s[1..] : s).ToArray();
        if (entries.Length == 0 || entries.Any(s => s.Length is 0 or > 32 || !s.All(char.IsAsciiLetterOrDigit)))
            throw new ArgumentException("Podaj rozszerzenia oddzielone przecinkami, np. jpg, png, webp. Nie używaj gwiazdek ani ścieżek.");
        return string.Join(",", entries.Select(s => "." + s.ToLowerInvariant()).Distinct());
    }
}
