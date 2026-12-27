using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

internal static class InstallationService
{
    internal static string Target => BrokerFile.GetUserAppDataPath;
    internal static bool RunningFromTarget => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)
        .Equals(Path.TrimEndingDirectorySeparator(Target), StringComparison.OrdinalIgnoreCase);

    internal static string Install() => SafeFiles.Install(AppContext.BaseDirectory, Target, BrokerFile.GetProjectName);

    internal static void Uninstall()
    {
        if (RunningFromTarget) throw new InvalidOperationException("Program działa z katalogu instalacji.");
        string target = Target;
        foreach (string directory in Directory.GetDirectories(target))
            BrokerFile.DeleteDirectory(directory);
        foreach (string file in Directory.GetFiles(target))
            if (!Path.GetExtension(file).Equals(".ini", StringComparison.OrdinalIgnoreCase) && !BrokerFile.DeleteFile(file))
                throw new IOException($"Nie usunięto {file}");
    }

    internal static void CreateShortcut()
    {
        string exe = Path.Combine(Target, BrokerFile.GetProjectName + ".exe");
        string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), BrokerFile.GetProjectName + ".lnk");
        if (File.Exists(exe))
            Shortcut.Create(link, exe, string.Empty, Target, BrokerFile.GetProjectName, string.Empty, exe);
    }
}
