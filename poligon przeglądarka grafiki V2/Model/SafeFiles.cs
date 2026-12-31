using Microsoft.VisualBasic.FileIO;
using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Wykonuje operacje plikowe z kontrolą kolizji i zabezpieczeniem zapisu.</summary>
internal static class SafeFiles
{
    /// <summary>Kopiuje lub przenosi plik, dodając numer do nazwy w razie kolizji.</summary>
    /// <param name="source">Ścieżka pliku źródłowego.</param>
    /// <param name="folder">Katalog docelowy.</param>
    /// <param name="copy">Wartość <see langword="true"/> oznacza kopiowanie, a <see langword="false"/> przenoszenie.</param>
    /// <returns>Rzeczywista ścieżka docelowa po rozstrzygnięciu kolizji nazw.</returns>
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

    /// <summary>Wybiera koder JPEG lub PNG na podstawie rozszerzenia pliku docelowego.</summary>
    /// <param name="image">Piksele obrazu do zapisania.</param>
    /// <param name="path">Ścieżka pliku obrazu.</param>
    /// <param name="quality">Jakość kompresji JPEG. Koder PNG pomija ten parametr.</param>
    /// <exception cref="System.NotSupportedException">Rozszerzenie nie odpowiada formatowi JPEG ani PNG.</exception>
    public static void Save(BitmapSource image, string path, int quality = 92) => Save(image, path, null, quality);

    /// <summary>Koduje obraz i dołącza opcjonalne dane EXIF przed zastąpieniem pliku.</summary>
    internal static void Save(BitmapSource image, string path, ExifBlock? exif, int quality = 92,
        bool overwrite = true, CancellationToken token = default)
    {
        BitmapEncoder encoder = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = quality },
            ".png" => new PngBitmapEncoder(),
            _ => throw new NotSupportedException(Txt.Get("Message.ChooseSaveAsAndSelectJpg"))
        };
        encoder.Frames.Add(BitmapFrame.Create(image, null, null, null));
        Write(path, stream =>
        {
            if (exif == null) encoder.Save(stream);
            else
            {
                using var encoded = new MemoryStream();
                encoder.Save(encoded);
                exif.Write(stream, encoded, encoder is JpegBitmapEncoder, image.PixelWidth, image.PixelHeight);
            }
        }, overwrite, token);
    }

    /// <summary>Zapisuje zawartość do pliku tymczasowego przed zastąpieniem pliku docelowego.</summary>
    /// <param name="path">Ścieżka docelowa.</param>
    /// <param name="write">Funkcja zapisująca dane do otwartego strumienia pliku tymczasowego.</param>
    /// <remarks>Plik tymczasowy powstaje w katalogu docelowym. Jeśli zapis się nie powiedzie, poprzednia wersja pozostaje na miejscu.</remarks>
    /// <param name="overwrite">Czy wolno zastąpić istniejący plik docelowy.</param>
    /// <param name="token">Pozwala wycofać zapis przed opublikowaniem pliku tymczasowego.</param>
    internal static void Write(string path, Action<Stream> write, bool overwrite = true, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        path = Path.GetFullPath(path);
        bool replace = File.Exists(path);
        if (replace && !overwrite) throw new IOException(Txt.Get("Message.TheDestinationFileAlreadyExists"));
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
            token.ThrowIfCancellationRequested();
            if (replace) File.Replace(temp, path, null);
            else File.Move(temp, path);
            owned = false;
        }
        finally
        {
            if (owned) File.Delete(temp);
        }
    }

    /// <summary>Zmienia nazwę pliku lub katalogu w obrębie tego samego katalogu nadrzędnego.</summary>
    /// <param name="source">Dotychczasowa ścieżka.</param>
    /// <param name="name">Nowa nazwa bez katalogu nadrzędnego.</param>
    /// <param name="directory">Określa, czy źródło jest katalogiem.</param>
    /// <returns>Pełna ścieżka po zmianie nazwy.</returns>
    public static string Rename(string source, string name, bool directory)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.EndsWith('.') || name.EndsWith(' '))
            throw new ArgumentException(Txt.Get("Message.EnterAFileNameWithoutA"));
        string parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(source)))
            ?? throw new IOException(Txt.Get("Message.CannotRenameADrive"));
        string target = Path.Combine(parent, name);
        if (directory) Directory.Move(source, target);
        else File.Move(source, target);
        return target;
    }

    /// <summary>Odrzuca ścieżkę prowadzącą do dowiązania.</summary>
    private static void RejectLink(string path)
    {
        var attributes = File.GetAttributes(path);
        if (!attributes.HasFlag(FileAttributes.ReparsePoint)) return;
        FileSystemInfo entry = attributes.HasFlag(FileAttributes.Directory)
            ? new DirectoryInfo(path) : new FileInfo(path);
        if (entry.LinkTarget != null)
            throw new IOException(Txt.Get("Message.OperationsOnLinksAreNotAllowed", path));
    }

    /// <summary>Przenosi lub kopiuje katalog, chroniąc przed zapisem we własnym poddrzewie.</summary>
    /// <param name="source">Ścieżka katalogu źródłowego.</param>
    /// <param name="destination">Pełna ścieżka nowego katalogu, łącznie z jego nazwą.</param>
    /// <param name="copy">Wartość <see langword="true"/> oznacza kopiowanie, a <see langword="false"/> przenoszenie.</param>
    /// <exception cref="System.IO.IOException">Cel istnieje, wskazuje źródło lub jego podkatalog albo kopiowanie nie powiodło się.</exception>
    public static void TransferDirectory(string source, string destination, bool copy,
        CancellationToken token = default, Action<string, int, int>? progress = null)
    {
        token.ThrowIfCancellationRequested();
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        if (Directory.GetParent(source) == null ||
            destination.Equals(source, StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException(Txt.Get("Message.CannotMoveADriveOrMove"));
        if (Path.Exists(destination)) throw new IOException(Txt.Get("Message.DestinationAlreadyExists0", destination));

        if (!copy && string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(destination), StringComparison.OrdinalIgnoreCase))
        {
            Directory.Move(source, destination);
            return;
        }

        // Między dyskami źródło pozostaje nienaruszone aż do publikacji całej kopii.
        string staging = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        if (Path.Exists(staging)) throw new IOException(Txt.Get("Message.WorkingFolderAlreadyExists"));
        try
        {
            CopyTree(source, staging, token, progress);
            Directory.Move(staging, destination);
            if (copy) return;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            throw new IOException(Txt.Get("Message.CopyInterruptedCheckTheWorkingFolder", staging, ex.Message), ex);
        }
        try
        {
            FileSystem.DeleteDirectory(source, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
        }
        catch (Exception ex)
        {
            throw new IOException(Txt.Get("Message.CopyReadyIn0CheckSource", destination, source, ex.Message), ex);
        }
    }

    /// <summary>Zbiera ścieżki, rozmiary i czasy modyfikacji do kontroli zmian podczas kopiowania.</summary>
    internal static IEnumerable<(string Path, long Size, DateTime Modified)> Snapshot(string folder, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        RejectLink(folder);
        yield return (folder, -1, Directory.GetLastWriteTimeUtc(folder));
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            RejectLink(entry.FullName);
            if (entry is FileInfo file)
                yield return (file.FullName, file.Length, file.LastWriteTimeUtc);
            else
                foreach (var child in Snapshot(entry.FullName, token))
                    yield return child;
        }
    }

    /// <summary>Kopiuje strukturę katalogów i sprawdza, czy źródło zmieniło się podczas operacji.</summary>
    private static void CopyTree(string source, string target, CancellationToken token = default,
        Action<string, int, int>? progress = null)
    {
        var entries = Snapshot(source, token).ToArray();
        int done = 0;
        try
        {
            foreach (var item in entries)
            {
                progress?.Invoke(item.Path, done, entries.Length);
                token.ThrowIfCancellationRequested();
                string dest = Path.Combine(target, Path.GetRelativePath(source, item.Path));
                if (item.Size < 0) Directory.CreateDirectory(dest);
                else File.Copy(item.Path, dest);
                done++;
            }
            if (!entries.SequenceEqual(Snapshot(source, token)))
                throw new IOException(Txt.Get("Message.SourceContentsChangedDuringCopying"));
            token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            // Usuwamy tylko utworzone elementy, nigdy obce pliki dodane do katalogu roboczego.
            while (done > 0)
            {
                var item = entries[--done];
                string dest = Path.GetFullPath(Path.GetRelativePath(source, item.Path), target);
                RejectLink(dest);
                if (item.Size < 0) Directory.Delete(dest);
                else if (new FileInfo(dest).Length == item.Size && File.GetLastWriteTimeUtc(dest) == item.Modified)
                    File.Delete(dest);
            }
            throw;
        }
    }

    /// <summary>Przygotowuje instalację w oddzielnym katalogu i zachowuje pliki INI poprzedniej wersji.</summary>
    /// <param name="source">Katalog z plikami programu.</param>
    /// <param name="target">Katalog docelowy.</param>
    /// <param name="name">Nazwa zestawu bez rozszerzenia.</param>
    /// <param name="dependencies">Wymagane biblioteki wydania lub wszystkie lokalne DLL, gdy pominięto listę.</param>
    /// <returns>Ścieżka zainstalowanego pliku wykonywalnego.</returns>
    public static string Install(string source, string target, string name, string[]? dependencies = null)
        => Install(source, target, name, dependencies, out _);

    /// <summary>Zwraca też dokładną lokalizację poprzedniej instalacji po udanej podmianie.</summary>
    internal static string Install(string source, string target, string name, string[]? dependencies, out string? previous,
        bool fresh = false, string? settings = null)
    {
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        if (source.Equals(target, StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException(Txt.Get("Message.RunTheInstallerFromOutsideThe"));

        string staging = target + ".new-" + Guid.NewGuid().ToString("N");
        string backup = target + ".backup-" + Guid.NewGuid().ToString("N");
        bool existing = Directory.Exists(target);
        if (fresh && existing) throw new IOException(Txt.Get("UI.InstallConflict") + " " + target);
        if (existing) RejectLink(target);
        Directory.CreateDirectory(staging);
        try
        {
            foreach (string suffix in new[] { ".exe", ".dll", ".deps.json", ".runtimeconfig.json" })
            {
                string file = name + suffix;
                File.Copy(Path.Combine(source, file), Path.Combine(staging, file));
            }
            var libraries = dependencies == null ? Directory.EnumerateFiles(source, "*.dll")
                : dependencies.Select(file => Path.Combine(source, file));
            foreach (string file in libraries)
            {
                RejectLink(file);
                string dest = Path.Combine(staging, Path.GetFileName(file));
                if (!File.Exists(dest)) File.Copy(file, dest);
            }
            CopyTree(Path.Combine(source, "Config"), Path.Combine(staging, "Config"));
            if (!File.Exists(Path.Combine(staging, "Config", "default.ini")))
                throw new IOException(Txt.Get("Message.MissingDefaultConfiguration"));
            if (Directory.Exists(Path.Combine(source, "Languages")))
                CopyTree(Path.Combine(source, "Languages"), Path.Combine(staging, "Languages"));
            if (Directory.Exists(Path.Combine(source, "Img")))
                CopyTree(Path.Combine(source, "Img"), Path.Combine(staging, "Img"));
            if (fresh && settings != null)
            {
                RejectLink(settings);
                File.Copy(settings, Path.Combine(staging, name + ".ini"), false);
            }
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
            throw new IOException(Txt.Get("Message.InstallationRollback", ex.Message, staging, backup), ex);
        }
        previous = existing ? backup : null;
        return Path.Combine(target, name + ".exe");
    }
}
