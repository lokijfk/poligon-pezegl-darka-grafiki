using System.Diagnostics;
using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Zarządza instalacją użytkownika i rozróżnia pakiet, instalację i samą konfigurację.</summary>
internal static class InstallationService
{
    internal static string Target => BrokerFile.GetUserAppDataPath;
    internal static string Version => typeof(App).Assembly.GetName().Version!.ToString(3);
    internal static bool RunningFromTarget => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)
        .Equals(Path.TrimEndingDirectorySeparator(Target), StringComparison.OrdinalIgnoreCase);

    /// <summary>Biblioteki dostarczane z wydaniem. Pomija pozostałości po innych kompilacjach.</summary>
    internal static readonly string[] Dependencies =
    [
        "CommunityToolkit.Mvvm.dll", "GongSolutions.WPF.DragDrop.dll", "MaterialDesignColors.dll",
        "MaterialDesignThemes.Wpf.dll", "Microsoft.Xaml.Behaviors.dll"
    ];

    internal static bool Complete(string folder, string name) =>
        new[] { name + ".exe", name + ".dll", name + ".deps.json", name + ".runtimeconfig.json",
                Path.Combine("Config", "default.ini") }.Concat(Dependencies)
            .All(file => File.Exists(Path.Combine(folder, file)));

    /// <summary>Pokazuje wersję znajdującą się na dysku bez wnioskowania o dostępności aktualizacji w sieci.</summary>
    internal static string Status()
    {
        if (RunningFromTarget) return $"Wersja {Version} · uruchomiono z profilu użytkownika";
        string name = BrokerFile.GetProjectName;
        if (!Complete(Target, name)) return $"Wersja {Version} · brak pełnej instalacji w profilu";
        try
        {
            string? installed = FileVersionInfo.GetVersionInfo(Path.Combine(Target, name + ".dll")).ProductVersion?.Split('+')[0];
            return $"Wersja pakietu: {Version} · w profilu: {installed ?? "nieznana"}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return $"Wersja {Version} · nie odczytano wersji w profilu";
        }
    }

    /// <summary>Sprawdza kompletność źródła przed rozpoczęciem podmiany katalogu.</summary>
    internal static string Install(out string? previous)
    {
        string name = BrokerFile.GetProjectName;
        if (!Complete(AppContext.BaseDirectory, name))
            throw new IOException("Niepełny pakiet. Rozpakuj całe archiwum wydania do osobnego katalogu.");
        return SafeFiles.Install(AppContext.BaseDirectory, Target, name, Dependencies, out previous);
    }

    /// <summary>Nie usuwa cudzych plików, dzienników ani konfiguracji.</summary>
    internal static IEnumerable<string> ProgramFiles(string target, string name)
    {
        if (!Directory.Exists(target) || File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Nieprawidłowy katalog instalacji.");
        foreach (var subfolder in new[] { "Config", "Img" })
        {
            var directory = Path.Combine(target, subfolder);
            if (Directory.Exists(directory) && File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Katalog instalacji zawiera dowiązanie: " + directory);
        }
        return new[] { name + ".exe", name + ".dll", name + ".deps.json", name + ".runtimeconfig.json",
            Path.Combine("Config", "default.ini"), Path.Combine("Img", "73042biohazard_109537(1).ico") }
            .Concat(Dependencies).Select(file => Path.Combine(target, file)).Where(File.Exists);
    }

    internal static void Uninstall()
    {
        if (RunningFromTarget) throw new InvalidOperationException("Program działa z katalogu instalacji.");
        foreach (string file in ProgramFiles(Target, BrokerFile.GetProjectName))
            if (!BrokerFile.DeleteFile(file)) throw new IOException($"Nie usunięto {file}");
    }

    internal static void CreateShortcut()
    {
        string exe = Path.Combine(Target, BrokerFile.GetProjectName + ".exe");
        string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), BrokerFile.GetProjectName + ".lnk");
        if (!File.Exists(exe)) throw new FileNotFoundException("Nie znaleziono aplikacji.", exe);
        Shortcut.Create(link, exe, string.Empty, Target, BrokerFile.GetProjectName, string.Empty, exe);
    }
}
