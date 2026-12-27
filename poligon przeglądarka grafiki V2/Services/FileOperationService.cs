using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

internal static class FileOperationService
{
    internal static string? TransferImage(string source, string destination, bool copy, string[] extensions)
    {
        if (!File.Exists(source) || !extensions.Contains(Path.GetExtension(source), StringComparer.OrdinalIgnoreCase))
            return null;
        if (!copy && Path.GetDirectoryName(Path.GetFullPath(source))!.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination)), StringComparison.OrdinalIgnoreCase))
            return null;
        return SafeFiles.TransferFile(source, destination, copy);
    }

    internal static string TransferFolder(string source, string destination, bool copy)
    {
        string target = Path.Combine(destination, Path.GetFileName(Path.TrimEndingDirectorySeparator(source)));
        SafeFiles.TransferDirectory(source, target, copy);
        return target;
    }

    internal static string CreateFolder(string parent)
    {
        string path = Path.Combine(parent, "Nowy katalog");
        for (int i = 1; Path.Exists(path); i++)
            path = Path.Combine(parent, $"Nowy katalog ({i})");
        return Directory.CreateDirectory(path).FullName;
    }

    internal static bool DeleteImage(string path, bool permanently) =>
        permanently ? BrokerFile.DeleteFileStrong(path) : BrokerFile.DeleteFile(path);
}
