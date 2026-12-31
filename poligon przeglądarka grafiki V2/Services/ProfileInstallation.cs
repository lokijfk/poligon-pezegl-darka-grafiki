using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Przechowuje lokalizację programu poza katalogiem podmienianym przy aktualizacji.</summary>
internal sealed class ProfileInstallation(string local)
{
    internal static readonly ProfileInstallation Current = new(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    private const string Folder = "Przeglądarka grafiki V2";
    internal string Legacy => Path.Combine(local, BrokerFile.GetProjectName);
    private string Root => Path.Combine(local, "Poligon");
    internal string Suggested => Path.Combine(Root, Folder);
    private string Pointer => Path.Combine(Root, "GrafikaV2", "installation.txt");
    private string Hint => Path.Combine(Root, "GrafikaV2", "install-hint.seen");

    internal static bool Installed(string folder) =>
        File.Exists(Path.Combine(folder, BrokerFile.GetProjectName + ".exe")) &&
        File.Exists(Path.Combine(folder, BrokerFile.GetProjectName + ".dll"));

    internal string Target
    {
        get
        {
            try
            {
                if (File.Exists(Pointer))
                {
                    var path = File.ReadAllText(Pointer).Trim();
                    if (Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\") &&
                        Path.GetFileName(path) == Folder) return Path.GetFullPath(path);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
            return Installed(Suggested) || !Installed(Legacy) ? Suggested : Legacy;
        }
    }

    internal bool CanMigrate => Target == Legacy && Installed(Legacy);

    /// <summary>Nowa instalacja otrzymuje własny, nieistniejący podkatalog. Nigdy nie zastępuje wybranego katalogu nadrzędnego.</summary>
    internal static string Destination(string parent)
    {
        string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        if (Path.GetFileName(path) != Folder) path = Path.Combine(path, Folder);
        if (path.StartsWith(@"\\") || Directory.Exists(path) || File.Exists(path))
            throw new IOException(Txt.Get("UI.InstallConflict") + " " + path);
        return path;
    }

    internal bool OfferOnce()
    {
        if (Installed(Target)) return false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Hint)!);
            using var marker = new FileStream(Hint, FileMode.CreateNew, FileAccess.Write);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Wskazuje nową kopię dopiero po zweryfikowaniu wszystkich wymaganych plików.</summary>
    internal void Activate(string target)
    {
        if (!InstallationService.Complete(target, BrokerFile.GetProjectName) || Path.GetFileName(target) != Folder)
            throw new IOException(Txt.Get("Message.IncompletePackageExtractTheEntireRelease"));
        Directory.CreateDirectory(Path.GetDirectoryName(Pointer)!);
        string temporary = Pointer + Guid.NewGuid().ToString("N");
        File.WriteAllText(temporary, target);
        File.Move(temporary, Pointer, true);
    }
}
