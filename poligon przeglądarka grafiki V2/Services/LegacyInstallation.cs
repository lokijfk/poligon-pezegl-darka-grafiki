using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Obsługuje instalację V1 bieżącego użytkownika z oryginalną pisownią nazwy.</summary>
internal static class LegacyInstallation
{
    internal const string Name = "poligon pezeglądarka grafiki";
    internal static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);
    internal static string Ini => Path.Combine(Folder, Name + ".ini");
    private static string Exe => Path.Combine(Folder, Name + ".exe");
    private static string Backup(string parent) => Directory.CreateDirectory(Path.Combine(parent, "V1-backup",
        DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff"))).FullName;

    /// <summary>Scala listy i kopiuje tylko rozpoznawane wartości. Zapisuje stan V2 przed zmianą.</summary>
    internal static string Import(string path, IniFile current)
    {
        if (!File.Exists(path)) throw new FileNotFoundException(path);
        var old = new IniFile(path);
        var roots = old.GetValue("Folders", "PathFolderTree").Split(';',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(Path.IsPathFullyQualified);
        string formats = old.GetValue("General", "Extension");
        var changes = new List<(string Section, string Key, string Value)>();
        foreach (string key in new[] { "SwitchToggleButton", "VisibleToolBar", "VisibleStatusBar", "VisibleFilesInTree" })
            if (bool.TryParse(old.GetValue("Interface", key), out bool flag))
                changes.Add(("Interface", key, flag.ToString()));
        string sort = old.GetValue("Sortowanie", "Sortowaniekryterium");
        string order = old.GetValue("Sortowanie", "Sortowaniekierunek");
        if (sort is "Data" or "Nazwa" or "Wielkość") changes.Add(("Sortowanie", "Sortowaniekryterium", sort));
        if (order is "Rosnąco" or "Malejąco") changes.Add(("Sortowanie", "Sortowaniekierunek", order));
        string color = old.GetValue("Color", "DropCollor");
        if (color.Length == 9 && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit))
            changes.Add(("Color", "DropCollor", color));
        if (roots.Any())
        {
            var merged = current.GetValue("Folders", "PathFolderTree").Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Concat(roots).Distinct(StringComparer.OrdinalIgnoreCase);
            changes.Add(("Folders", "PathFolderTree", string.Join(";", merged)));
        }
        if (!string.IsNullOrWhiteSpace(formats))
            changes.Add(("General", "Extension", BrowsingFilter.NormalizeExtensions(current.GetValue("General", "Extension") + "," + formats)));
        if (changes.Count == 0) throw new InvalidDataException(Txt.Get("Message.NoV1Settings"));
        string backup = Backup(Path.GetDirectoryName(current.IniPath)!);
        File.Copy(current.IniPath, Path.Combine(backup, Path.GetFileName(current.IniPath)));
        current.Update(copy =>
        {
            foreach (var (section, key, value) in changes) copy.SetValue(section, key, value);
        });
        return backup;
    }

    /// <summary>Wyklucza obce instalacje, dowiązania i działającą kopię programu.</summary>
    internal static void Verify()
    {
        if (!File.Exists(Exe) || new DirectoryInfo(Folder).LinkTarget != null || new FileInfo(Exe).LinkTarget != null ||
            !IsV1(Exe) ||
            AppContext.BaseDirectory.StartsWith(Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Txt.Get("Message.NoV1Installation", Folder));
        foreach (string file in ProgramFiles(Folder).Where(p => p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
        {
            var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file));
            foreach (var process in processes) process.Dispose();
            if (processes.Length > 0) throw new InvalidOperationException(Txt.Get("Message.CloseV1"));
        }
    }

    private static bool IsV1(string path)
    {
        var version = FileVersionInfo.GetVersionInfo(path);
        return version.FileMajorPart == 1 && string.Equals(version.OriginalFilename, Name + ".dll", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Ogranicza usuwanie do znanych składników. Zdjęcia i własne pliki użytkownika pozostają na dysku.</summary>
    internal static IEnumerable<string> ProgramFiles(string folder)
    {
        string[] names = [Name + ".exe", Name + ".dll", Name + ".deps.json", Name + ".runtimeconfig.json",
            Name + ".ini",
            "GongSolutions.WPF.DragDrop.dll", .. InstallationService.RequiredFor(new Version(2, 2, 2))];
        foreach (var file in names.Select(n => new FileInfo(Path.Combine(folder, n))))
            if (file.Exists && file.LinkTarget == null) yield return file.FullName;
        foreach (var variant in new DirectoryInfo(folder).EnumerateFiles(Name + "-*"))
            if (variant.LinkTarget == null && variant.Extension.ToLowerInvariant() is ".exe" or ".dll" && IsV1(variant.FullName))
                yield return variant.FullName;
        var logs = new DirectoryInfo(Path.Combine(folder, "Log"));
        if (logs.Exists && logs.LinkTarget == null)
            foreach (var file in logs.EnumerateFiles("log - ????-??-??.txt"))
                if (file.LinkTarget == null) yield return file.FullName;
    }

    internal static string[] Links(string desktop, string exe) =>
        Directory.EnumerateFiles(desktop, "*.lnk").Where(link =>
        {
            try { return new FileInfo(link).LinkTarget == null && string.Equals(Shortcut.Target(link), exe, StringComparison.OrdinalIgnoreCase); }
            catch (System.Runtime.InteropServices.COMException) { return false; }
        }).ToArray();

    /// <summary>Przenosi znane składniki do Kosza. Przy błędzie przywraca pliki z katalogu roboczego.</summary>
    internal static string Remove()
    {
        Verify();
        string backup = RemoveFiles(Folder, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            InstallationService.Target, Registry.CurrentUser, staging => FileSystem.DeleteDirectory(staging,
                UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException));
        ImageAssociations.SHChangeNotify(0x08000000, 0, 0, 0);
        return backup;
    }

    internal static string RemoveFiles(string folder, string desktop, string backupRoot, RegistryKey user, Action<string> recycle)
    {
        string exe = Path.Combine(folder, Name + ".exe");
        var registry = new LegacyAssociations(user, exe);
        var entries = registry.Scan();
        var backup = Backup(backupRoot);
        var files = ProgramFiles(folder).ToArray();
        string ini = Path.Combine(folder, Name + ".ini");
        if (files.Contains(ini)) File.Copy(ini, Path.Combine(backup, Name + ".ini"));
        File.WriteAllText(Path.Combine(backup, "associations.json"), JsonSerializer.Serialize(entries));
        var links = Links(desktop, exe);
        string staging = Path.Combine(folder, "V1-" + Guid.NewGuid().ToString("N"));
        var moved = new Stack<(string From, string To)>();
        Directory.CreateDirectory(staging);
        try
        {
            foreach (string file in files.Concat(links))
            {
                if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(Shortcut.Target(file), exe, StringComparison.OrdinalIgnoreCase)) continue;
                string dest = Path.Combine(staging, Path.GetFileName(file));
                File.Move(file, dest);
                moved.Push((file, dest));
            }
            registry.Remove(entries, () => recycle(staging));
        }
        catch
        {
            foreach (var (from, to) in moved)
                if (File.Exists(to) && !Path.Exists(from)) File.Move(to, from);
            if (Directory.Exists(staging) && !Directory.EnumerateFileSystemEntries(staging).Any()) Directory.Delete(staging);
            throw;
        }
        string logs = Path.Combine(folder, "Log");
        if (Directory.Exists(logs) && new DirectoryInfo(logs).LinkTarget == null && !Directory.EnumerateFileSystemEntries(logs).Any())
            Directory.Delete(logs);
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        return backup;
    }
}
