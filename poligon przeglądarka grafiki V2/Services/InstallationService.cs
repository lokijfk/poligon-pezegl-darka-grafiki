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
        "CommunityToolkit.Mvvm.dll", "MaterialDesignColors.dll",
        "MaterialDesignThemes.Wpf.dll", "Microsoft.Xaml.Behaviors.dll"
    ];

    internal static bool Complete(string folder, string name) =>
        new[] { name + ".exe", name + ".dll", name + ".deps.json", name + ".runtimeconfig.json",
                Path.Combine("Config", "default.ini") }.Concat(Dependencies)
            .All(file => File.Exists(Path.Combine(folder, file)));

    /// <summary>Pokazuje wersję znajdującą się na dysku bez wnioskowania o dostępności aktualizacji w sieci.</summary>
    internal static string Status()
    {
        if (RunningFromTarget) return Txt.Get("Message.Version0RunningFromUserProfile", Version);
        string name = BrokerFile.GetProjectName;
        if (!Complete(Target, name)) return Txt.Get("Message.Version0NoCompleteInstallationIn", Version);
        try
        {
            string? installed = FileVersionInfo.GetVersionInfo(Path.Combine(Target, name + ".dll")).ProductVersion?.Split('+')[0];
            return Txt.Get("Message.PackageVersion0Installed1", Version, installed ?? Txt.Get("UI.Unknown"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return Txt.Get("Message.Version0CouldNotReadInstalled", Version);
        }
    }

    /// <summary>Sprawdza kompletność źródła przed rozpoczęciem podmiany katalogu.</summary>
    internal static string Install(out string? previous)
    {
        string name = BrokerFile.GetProjectName;
        if (!Complete(AppContext.BaseDirectory, name))
            throw new IOException(Txt.Get("Message.IncompletePackageExtractTheEntireRelease"));
        return SafeFiles.Install(AppContext.BaseDirectory, Target, name, Dependencies, out previous);
    }

    /// <summary>Nie usuwa cudzych plików, dzienników ani konfiguracji.</summary>
    internal static IEnumerable<string> ProgramFiles(string target, string name)
    {
        if (!Directory.Exists(target) || File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException(Txt.Get("Message.InvalidInstallationFolder"));
        foreach (var subfolder in new[] { "Config", "Img", "Languages" })
        {
            var directory = Path.Combine(target, subfolder);
            if (Directory.Exists(directory) && File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException(Txt.Get("Message.InstallationFolderContainsALink") + directory);
        }
        return new[] { name + ".exe", name + ".dll", name + ".deps.json", name + ".runtimeconfig.json",
            Path.Combine("Config", "default.ini"), Path.Combine("Img", "73042biohazard_109537(1).ico") }
            .Concat(Localization.Files.Select(file => Path.Combine("Languages", file)))
            .Concat(Dependencies).Select(file => Path.Combine(target, file)).Where(File.Exists);
    }

    internal static void Uninstall()
    {
        if (RunningFromTarget) throw new InvalidOperationException(Txt.Get("Message.TheAppIsRunningFromThe"));
        foreach (string file in ProgramFiles(Target, BrokerFile.GetProjectName))
            if (!BrokerFile.DeleteFile(file)) throw new IOException(Txt.Get("Message.CouldNotDelete0", file));
    }

    internal static void CreateShortcut()
    {
        string exe = Path.Combine(Target, BrokerFile.GetProjectName + ".exe");
        string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), BrokerFile.GetProjectName + ".lnk");
        if (!File.Exists(exe)) throw new FileNotFoundException(Txt.Get("Message.ApplicationNotFound"), exe);
        Shortcut.Create(link, exe, string.Empty, Target, BrokerFile.GetProjectName, string.Empty, exe);
    }
}
