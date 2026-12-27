using poligon_pezeglądarka_grafiki.Model;
using System.Diagnostics;
using System.IO;

namespace poligon_pezeglądarka_grafiki.Services;

internal static class DirectoryService
{
    internal static int CountFiles(string path, string[] extensions)
    {
        if (!Directory.Exists(path)) return 0;
        return Directory.EnumerateFiles(path)
            .Count(file => extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase));
    }

    internal static TreeModel ScanFolder(string path, string[] extensions, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var directory = new DirectoryInfo(path);
        var node = new TreeModel { Name = directory.Name, Path = path };
        try
        {
            int count = 0;
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if (entry is DirectoryInfo sub)
                {
                    if (sub.LinkTarget == null && BrokerFile.AtrDir(sub.FullName))
                        node.AddChild(ScanFolder(sub.FullName, extensions, token));
                }
                else if (extensions.Contains(entry.Extension, StringComparer.OrdinalIgnoreCase))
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
