using System.Diagnostics;
using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Zarządza instalacją użytkownika i rozróżnia pakiet, instalację i samą konfigurację.</summary>
internal static class InstallationService
{
    internal static string Target => ProfileInstallation.Current.Target;
    internal static string Version => typeof(App).Assembly.GetName().Version!.ToString(3);
    internal static bool RunningFromTarget => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)
        .Equals(Path.TrimEndingDirectorySeparator(Target), StringComparison.OrdinalIgnoreCase);

    /// <summary>Biblioteki dostarczane z wydaniem. Pomija pozostałości po innych kompilacjach.</summary>
    internal static readonly string[] Dependencies =
    [
        "SharpCompress.dll", "pdfium.dll", "PDFium.Licenses.zip",
        "CommunityToolkit.Mvvm.dll", "MaterialDesignColors.dll",
        "MaterialDesignThemes.Wpf.dll", "Microsoft.Xaml.Behaviors.dll",
        "Magick.NET.Core.dll", "Magick.NET-Q8-x64.dll", "Magick.Native-Q8-x64.dll", "Magick.Notice.txt"
    ];

    internal static IEnumerable<string> RequiredFor(Version? version) =>
        Dependencies.Where(d => version == null || version >= new Version(2, 7, 0) ||
            (d is not ("SharpCompress.dll" or "pdfium.dll" or "PDFium.Licenses.zip") &&
             (version >= new Version(2, 3, 0) || !d.StartsWith("Magick.", StringComparison.Ordinal))));

    internal static bool Complete(string folder, string name, Version? version = null) =>
        new[] { name + ".exe", name + ".dll", name + ".deps.json", name + ".runtimeconfig.json",
                Path.Combine("Config", "default.ini") }.Concat(RequiredFor(version))
            .All(file => File.Exists(Path.Combine(folder, file)));

    /// <summary>Pokazuje wersję znajdującą się na dysku bez wnioskowania o dostępności aktualizacji w sieci.</summary>
    internal static string Status()
    {
        if (RunningFromTarget) return Txt.Get("Message.Version0RunningFromUserProfile", Version);
        string name = BrokerFile.GetProjectName;
        if (!ProfileInstallation.Installed(Target)) return Txt.Get("Message.Version0NoCompleteInstallationIn", Version);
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
    internal static string Install(out string? previous, string? destination = null, string? settings = null)
        => InstallFrom(AppContext.BaseDirectory, ProfileInstallation.Current, out previous, destination, settings);

    /// <summary>Instaluje zweryfikowaną paczkę w wybranym profilu lub aktualizuje działającą instalację.</summary>
    internal static string InstallFrom(string source, ProfileInstallation profile, out string? previous,
        string? destination = null, string? settings = null)
    {
        string name = BrokerFile.GetProjectName;
        if (!Complete(source, name))
            throw new IOException(Txt.Get("Message.IncompletePackageExtractTheEntireRelease"));
        string target = destination ?? profile.Target;
        if (destination != null) target = ProfileInstallation.Destination(destination);
        else if (!ProfileInstallation.Installed(target)) throw new IOException(Txt.Get("Message.InvalidInstallationFolder"));
        string exe = SafeFiles.Install(source, target, name, Dependencies, out previous,
            fresh: destination != null, settings: settings);
        if (destination != null) profile.Activate(target);
        return exe;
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
