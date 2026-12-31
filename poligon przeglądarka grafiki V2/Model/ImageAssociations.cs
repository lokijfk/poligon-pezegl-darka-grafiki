using Microsoft.Win32;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Rejestruje formaty w profilu użytkownika. Wybór programu domyślnego pozostawia systemowi.</summary>
internal sealed class ImageAssociations(RegistryKey user, RegistryKey classes,
    Func<string, ImageAssociations.DefaultApp>? query = null, string? iconFolder = null)
{
    internal const string Name = "Poligon Grafika V2";
    internal const string Id = "Poligon.Grafika.V2.Image";
    internal const string Root = @"Software\Poligon\GrafikaV2";
    private const string Capabilities = Root + @"\Capabilities";
    private const string Formats = Capabilities + @"\FileAssociations";
    private const string Registered = @"Software\RegisteredApplications";
    private const string Handler = @"Software\Classes\" + Id;
    private const string Command = Handler + @"\shell\open\command";
    internal static readonly string[] Extensions = BrokerIni.DefaultExtensions.Split(',');
    private static readonly string Application = @"Software\Classes\Applications\" + BrokerFile.GetProjectName + ".exe";
    private static readonly string Supported = Application + @"\SupportedTypes";
    internal static string FormatId(string extension) => "Poligon.Grafika.V2" + extension;
    private static readonly HashSet<string> OwnIds = new(Extensions.Select(FormatId).Append(Id)
        .Append(@"Applications\" + BrokerFile.GetProjectName + ".exe"), StringComparer.OrdinalIgnoreCase);

    /// <summary>Stan rejestracji, wybór systemowy i ostatnia kopia sprzed włączenia formatu.</summary>
    internal record Entry(string Extension, bool Enabled, string Current, string? Previous, string? AppName, bool IsDefault);

    internal record DefaultApp(string? ProgId, string? DisplayName, string? Executable);

    /// <summary>Zapytania powłoki dotyczą rzeczywistego wyboru w Windows. Testy mogą podać własny profil.</summary>
    internal static ImageAssociations ForCurrentUser() => new(Registry.CurrentUser, Registry.ClassesRoot,
        QueryWindows, FormatIcons.ProfileFolder);

    private enum AssociationString { Executable = 2, FriendlyAppName = 4, ProgId = 20 }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int AssocQueryStringW(uint flags, AssociationString type, string extension,
        string? extra, [Out] StringBuilder output, ref uint length);

    private static string? Query(string extension, AssociationString type)
    {
        const uint ignoreUnknown = 0x400;
        var buffer = new StringBuilder(512);
        uint length = (uint)buffer.Capacity;
        int hr = AssocQueryStringW(ignoreUnknown, type, extension, null, buffer, ref length);
        if (hr == 1 && length is > 512 and <= 32768)
        {
            buffer.EnsureCapacity((int)length);
            hr = AssocQueryStringW(ignoreUnknown, type, extension, null, buffer, ref length);
        }
        return hr == 0 && buffer.Length > 0 ? buffer.ToString() : null;
    }

    internal static DefaultApp QueryWindows(string extension) => new(Query(extension, AssociationString.ProgId),
        Query(extension, AssociationString.FriendlyAppName), Query(extension, AssociationString.Executable));

    internal static string SettingsUri(bool direct) => "ms-settings:defaultapps" +
        (direct ? "?registeredAppUser=" + Uri.EscapeDataString(Name) : "");

    internal bool RegisteredForUser => Read(user, Registered, Name) == Capabilities;

    /// <summary>Przenosi rejestrację aktywnych rozszerzeń bez zmiany wyboru użytkownika w Windows.</summary>
    internal bool Retarget(string exe)
    {
        return Repair(exe) > 0;
    }

    /// <summary>Odtwarza wyłącznie powiązania potwierdzone wpisem Poligonu. Kopia dawnego ProgID nie oznacza rejestracji.</summary>
    internal int Repair(string exe)
    {
        var entries = List();
        var active = entries.Where(e => e.Enabled || e.IsDefault || HasValue(Supported, e.Extension) ||
            HasValue(OpenWith(e.Extension), FormatId(e.Extension)) || HasValue(OpenWith(e.Extension), Id))
            .Select(e => e.Extension).ToHashSet();
        if (active.Count > 0) WriteFormats(active, exe, entries, repair: true);
        return active.Count;
    }

    private bool HasValue(string path, string name)
    {
        using var key = user.OpenSubKey(path);
        return key?.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase) == true;
    }

    private static string Backup(string ext) => Root + @"\AssociationBackup\" + ext;
    private static string OpenWith(string ext) => @"Software\Classes\" + ext + @"\OpenWithProgids";

    private static string? Read(RegistryKey root, string path, string name = "")
    {
        using var key = root.OpenSubKey(path);
        return key?.GetValue(name) as string;
    }

    /// <summary>Preferuje wybór powłoki. W razie braku wyniku sprawdza klasy i poprzednie wersje wpisów Windows.</summary>
    internal Entry[] List() => Extensions.Select(ext =>
    {
        string path = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext;
        var app = query?.Invoke(ext);
        string choice = app?.ProgId ?? Read(user, path + @"\UserChoiceLatest\ProgId", "ProgId")
            ?? Read(user, path + @"\UserChoice", "ProgId")
            ?? Read(classes, ext) ?? "";
        bool ours = IsOurs(choice) || (app?.Executable is string exe &&
            string.Equals(Read(user, Command), $"\"{exe}\" \"%1\"", StringComparison.OrdinalIgnoreCase));
        string? mapped = Read(user, Formats, ext);
        return new Entry(ext, mapped == Id || mapped == FormatId(ext), choice, Read(user, Backup(ext), "ProgId"),
            ours ? Name : app?.DisplayName ?? Path.GetFileNameWithoutExtension(app?.Executable), ours);
    }).ToArray();

    /// <summary>Pokazuje nazwę klasy, zachowując identyfikator w kopii.</summary>
    internal string Describe(string? id)
    {
        if (string.IsNullOrEmpty(id)) return Txt.Get("Message.NoEntry");
        if (IsOurs(id)) return Name;
        string? title = id.IndexOfAny(['\\', '/']) < 0 ? Read(classes, id) : null;
        return string.IsNullOrWhiteSpace(title) || title.StartsWith('@') ? id : title;
    }

    private static bool IsOurs(string id) => OwnIds.Contains(id);

    private void Put(string path, string name, string value)
    {
        using var key = user.CreateSubKey(path);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    /// <summary>Usuwa wyłącznie nazwaną wartość, nigdy cały klucz współdzielony z innymi aplikacjami.</summary>
    private void Remove(string path, string name)
    {
        using var key = user.OpenSubKey(path, true);
        key?.DeleteValue(name, false);
    }

    /// <summary>Zachowuje poprzedni ProgID przed pierwszą zmianą i chroni aktywne skojarzenia.</summary>
    internal string[] Apply(ISet<string> selected, string exe) => WriteFormats(selected, exe, List(), repair: false);

    private string[] WriteFormats(ISet<string> selected, string exe, Entry[] entries, bool repair)
    {
        var blocked = entries.Where(e => !selected.Contains(e.Extension) && e.IsDefault)
            .Select(e => e.Extension).ToArray();
        bool any = blocked.Length > 0 || Extensions.Any(selected.Contains);
        if (!any && !entries.Any(e => e.Enabled)) return blocked;
        if (Read(user, Registered, Name) is string other && other != Capabilities)
            throw new InvalidOperationException(Txt.Get("Message.AnotherProgramAlreadyUsesThisRegistration"));
        var icons = new Dictionary<string, string>();
        if (any)
        {
            if (!File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(exe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Txt.Get("Message.StartTheProgramFromItsExe"));
            // Generujemy kompletny zestaw przed pierwszą zmianą w rejestrze.
            string folder = iconFolder ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(exe))!, "Icons");
            foreach (var e in entries.Where(e => selected.Contains(e.Extension) || e.IsDefault))
            {
                string ext = e.Extension;
                icons[ext] = ext is ".ico" or ".cur" ? "%1" : $"\"{FormatIcons.Save(folder, ext)}\",0";
            }
            // Ten identyfikator może być nadal zapisany w chronionym UserChoice starszych wersji.
            Put(Handler, "", Txt.Get("Message.Image") + Name);
            Put(Command, "", $"\"{exe}\" \"%1\"");
            Put(Handler + @"\DefaultIcon", "", $"\"{exe}\",0");
            Put(Handler + @"\Application", "ApplicationName", Name);
            Put(Handler + @"\Application", "ApplicationIcon", $"\"{exe}\",0");
            Put(Application, "FriendlyAppName", Name);
            Put(Application + @"\shell\open\command", "", $"\"{exe}\" \"%1\"");
            Put(Application + @"\DefaultIcon", "", $"\"{exe}\",0");
            Put(Capabilities, "ApplicationIcon", $"\"{exe}\",0");
            Put(Capabilities, "ApplicationName", Name);
            Put(Capabilities, "ApplicationDescription", Txt.Get("Message.BrowseAndEditPhotos"));
            Put(Registered, Name, Capabilities);
        }
        foreach (var e in entries)
        {
            string ext = e.Extension;
            string id = FormatId(ext);
            string handler = @"Software\Classes\" + id;
            if (selected.Contains(ext) || e.IsDefault)
            {
                if (!repair && !e.Enabled && !e.IsDefault)
                {
                    if (e.Previous != null && e.Previous != e.Current)
                        Put(Backup(ext), DateTime.UtcNow.Ticks.ToString(), e.Previous);
                    Put(Backup(ext), "ProgId", e.Current);
                }
                Put(handler, "", Txt.Get("Message.Image") + ext[1..].ToUpperInvariant() + " · " + Name);
                Put(handler + @"\shell\open\command", "", $"\"{exe}\" \"%1\"");
                Put(handler + @"\DefaultIcon", "", icons[ext]);
                Put(handler + @"\Application", "ApplicationName", Name);
                Put(handler + @"\Application", "ApplicationIcon", $"\"{exe}\",0");
                Put(Supported, ext, "");
                using var key = user.CreateSubKey(OpenWith(ext));
                key.SetValue(id, Array.Empty<byte>(), RegistryValueKind.None);
                bool legacy = Id.Equals(e.Current, StringComparison.OrdinalIgnoreCase);
                Put(Formats, ext, legacy ? Id : id);
                if (legacy) key.SetValue(Id, Array.Empty<byte>(), RegistryValueKind.None);
                else key.DeleteValue(Id, false);
            }
            else if (e.Enabled && !repair)
            {
                Remove(OpenWith(ext), Id);
                Remove(OpenWith(ext), id);
                Remove(Supported, ext);
                Remove(Formats, ext);
                Remove(handler + @"\shell\open\command", "");
                Remove(handler + @"\DefaultIcon", "");
                Remove(handler + @"\Application", "ApplicationName");
                Remove(handler + @"\Application", "ApplicationIcon");
                Remove(handler, "");
            }
        }
        if (!any)
        {
            Remove(Registered, Name);
            Remove(Capabilities, "ApplicationName");
            Remove(Capabilities, "ApplicationDescription");
            Remove(Capabilities, "ApplicationIcon");
            Remove(Application, "FriendlyAppName");
            Remove(Application + @"\shell\open\command", "");
            Remove(Application + @"\DefaultIcon", "");
            Remove(Handler + @"\DefaultIcon", "");
            Remove(Handler + @"\Application", "ApplicationName");
            Remove(Handler + @"\Application", "ApplicationIcon");
            Remove(Command, "");
            Remove(Handler, "");
        }
        return blocked;
    }

    /// <summary>Powiadamia Eksplorator o zmianie dostępnych aplikacji.</summary>
    [DllImport("shell32.dll")]
    internal static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
