using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Wykonuje operacje dyskowe na obrazach i katalogach.</summary>
internal static class FileOperationService
{
    /// <summary>Filtruje formaty obrazów i pomija przenoszenie pliku do jego bieżącego katalogu.</summary>
    /// <param name="source">Ścieżka pliku źródłowego.</param>
    /// <param name="destination">Katalog docelowy.</param>
    /// <param name="copy">Wartość <see langword="true"/> oznacza kopiowanie, a <see langword="false"/> przenoszenie.</param>
    /// <param name="extensions">Rozszerzenia z kropką, porównywane bez rozróżniania wielkości liter.</param>
    /// <returns>Ścieżka wynikowa lub <see langword="null"/>, jeśli operację pominięto.</returns>
    internal static string? TransferImage(string source, string destination, bool copy, string[] extensions)
    {
        if (!File.Exists(source) || !extensions.Contains(Path.GetExtension(source), StringComparer.OrdinalIgnoreCase))
            return null;
        if (!copy && Path.GetDirectoryName(Path.GetFullPath(source))!.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination)), StringComparison.OrdinalIgnoreCase))
            return null;
        return SafeFiles.TransferFile(source, destination, copy);
    }

    /// <summary>Umieszcza katalog źródłowy pod jego nazwą w katalogu docelowym.</summary>
    internal static string TransferFolder(string source, string destination, bool copy)
    {
        string target = Path.Combine(destination, Path.GetFileName(Path.TrimEndingDirectorySeparator(source)));
        SafeFiles.TransferDirectory(source, target, copy);
        return target;
    }

    /// <summary>Tworzy katalog z kolejnym wolnym numerem, uwzględniając również nazwy plików.</summary>
    internal static string CreateFolder(string parent)
    {
        string path = Path.Combine(parent, "Nowy katalog");
        for (int i = 1; Path.Exists(path); i++)
            path = Path.Combine(parent, $"Nowy katalog ({i})");
        return Directory.CreateDirectory(path).FullName;
    }

    /// <summary>Kieruje zdjęcie do Kosza lub usuwa je trwale zgodnie z wyborem użytkownika.</summary>
    internal static bool DeleteImage(string path, bool permanently) =>
        permanently ? BrokerFile.DeleteFileStrong(path) : BrokerFile.DeleteFile(path);
}
