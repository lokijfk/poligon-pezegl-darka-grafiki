using Microsoft.VisualBasic.FileIO;
using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Model;

internal static class SafeFiles
{
    public static string TransferFile(string source, string folder, bool copy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);

        string destination = Path.Combine(folder, Path.GetFileName(source));
        string stem = Path.GetFileNameWithoutExtension(source);
        string extension = Path.GetExtension(source);
        for (int i = 1; Path.Exists(destination); i++)
            destination = Path.Combine(folder, $"{stem}({i}){extension}");

        if (copy) File.Copy(source, destination, overwrite: false);
        else File.Move(source, destination);
        return destination;
    }

    public static void Save(BitmapSource image, string path, int quality = 92)
    {
        BitmapEncoder encoder = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = quality },
            ".png" => new PngBitmapEncoder(),
            _ => throw new NotSupportedException("Wybierz Zapisz jako i format JPG, JPEG lub PNG.")
        };
        encoder.Frames.Add(BitmapFrame.Create(image));
        Write(path, encoder.Save);
    }

    internal static void Write(string path, Action<Stream> write)
    {
        path = Path.GetFullPath(path);
        bool replace = File.Exists(path);
        if (replace) RejectLink(path);
        string temp = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        bool owned = false;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                owned = true;
                write(stream);
                stream.Flush(true);
            }
            if (replace) File.Replace(temp, path, null);
            else File.Move(temp, path);
            owned = false;
        }
        finally
        {
            if (owned) File.Delete(temp);
        }
    }

    public static string Rename(string source, string name, bool directory)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.EndsWith('.') || name.EndsWith(' '))
            throw new ArgumentException("Podaj samą nazwę bez ścieżki, końcowej kropki lub spacji.");
        string parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(source)))
            ?? throw new IOException("Nie można zmienić nazwy dysku.");
        string target = Path.Combine(parent, name);
        if (directory) Directory.Move(source, target);
        else File.Move(source, target);
        return target;
    }

    private static void RejectLink(string path)
    {
        var attributes = File.GetAttributes(path);
        if (!attributes.HasFlag(FileAttributes.ReparsePoint)) return;
        FileSystemInfo entry = attributes.HasFlag(FileAttributes.Directory)
            ? new DirectoryInfo(path) : new FileInfo(path);
        if (entry.LinkTarget != null)
            throw new IOException($"Operacja na dowiązaniu jest niedozwolona: {path}");
    }

    public static void TransferDirectory(string source, string destination, bool copy)
    {
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        if (Directory.GetParent(source) == null ||
            destination.Equals(source, StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Nie można przenieść dysku ani folderu do siebie lub własnego podfolderu.");
        if (Path.Exists(destination)) throw new IOException($"Cel już istnieje: {destination}");

        if (!copy && string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(destination), StringComparison.OrdinalIgnoreCase))
        {
            Directory.Move(source, destination);
            return;
        }

        // Między dyskami źródło pozostaje nienaruszone aż do publikacji całej kopii.
        string staging = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        if (Path.Exists(staging)) throw new IOException("Katalog roboczy już istnieje.");
        try
        {
            CopyTree(source, staging);
            Directory.Move(staging, destination);
            if (copy) return;
        }
        catch (Exception ex)
        {
            throw new IOException($"Przerwano kopiowanie. Sprawdź katalog roboczy {staging}. {ex.Message}", ex);
        }
        try
        {
            FileSystem.DeleteDirectory(source, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
        }
        catch (Exception ex)
        {
            throw new IOException($"Kopia gotowa w {destination}. Sprawdź źródło {source}: {ex.Message}", ex);
        }
    }

    private static IEnumerable<(string Path, long Size, DateTime Modified)> Snapshot(string folder)
    {
        RejectLink(folder);
        yield return (folder, -1, Directory.GetLastWriteTimeUtc(folder));
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            RejectLink(entry.FullName);
            if (entry is FileInfo file)
                yield return (file.FullName, file.Length, file.LastWriteTimeUtc);
            else
                foreach (var child in Snapshot(entry.FullName))
                    yield return child;
        }
    }

    private static void CopyTree(string source, string target)
    {
        var entries = Snapshot(source).ToArray();
        foreach (var item in entries)
        {
            string dest = Path.Combine(target, Path.GetRelativePath(source, item.Path));
            if (item.Size < 0) Directory.CreateDirectory(dest);
            else File.Copy(item.Path, dest);
        }
        if (!entries.SequenceEqual(Snapshot(source)))
            throw new IOException("Zawartość źródła zmieniła się podczas kopiowania.");
    }

    public static string Install(string source, string target, string name)
    {
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        if (source.Equals(target, StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Uruchom instalator spoza katalogu instalacji.");

        string staging = target + ".new-" + Guid.NewGuid().ToString("N");
        string backup = target + ".backup-" + Guid.NewGuid().ToString("N");
        bool existing = Directory.Exists(target);
        if (existing) RejectLink(target);
        Directory.CreateDirectory(staging);
        try
        {
            foreach (string suffix in new[] { ".exe", ".dll", ".deps.json", ".runtimeconfig.json" })
            {
                string file = name + suffix;
                File.Copy(Path.Combine(source, file), Path.Combine(staging, file));
            }
            foreach (string file in Directory.EnumerateFiles(source, "*.dll"))
            {
                string dest = Path.Combine(staging, Path.GetFileName(file));
                if (!File.Exists(dest)) File.Copy(file, dest);
            }
            CopyTree(Path.Combine(source, "Config"), Path.Combine(staging, "Config"));
            if (!File.Exists(Path.Combine(staging, "Config", "default.ini")))
                throw new IOException("Brak konfiguracji domyślnej.");
            if (Directory.Exists(Path.Combine(source, "Img")))
                CopyTree(Path.Combine(source, "Img"), Path.Combine(staging, "Img"));
            if (existing)
            {
                foreach (string ini in Directory.EnumerateFiles(target, "*.ini"))
                    File.Copy(ini, Path.Combine(staging, Path.GetFileName(ini)));
                Directory.Move(target, backup);
            }
            try
            {
                Directory.Move(staging, target);
            }
            catch
            {
                if (existing) Directory.Move(backup, target);
                throw;
            }
        }
        catch (Exception ex)
        {
            throw new IOException($"{ex.Message}\nKatalog roboczy: {staging}\nKopia poprzedniej wersji: {backup}", ex);
        }
        return Path.Combine(target, name + ".exe");
    }
}
