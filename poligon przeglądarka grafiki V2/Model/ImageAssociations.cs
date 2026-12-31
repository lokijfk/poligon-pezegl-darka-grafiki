using Microsoft.Win32;
using System.IO;
using System.Runtime.InteropServices;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Rejestruje formaty w profilu użytkownika. Wybór programu domyślnego pozostawia systemowi.</summary>
internal sealed class ImageAssociations(RegistryKey user, RegistryKey classes)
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

    /// <summary>Stan rejestracji, wybór systemowy i ostatnia kopia sprzed włączenia formatu.</summary>
    internal record Entry(string Extension, bool Enabled, string Current, string? Previous);

    /// <summary>Przenosi rejestrację aktywnych rozszerzeń bez zmiany wyboru użytkownika w Windows.</summary>
    internal bool Retarget(string exe)
    {
        var active = List().Where(e => e.Enabled).Select(e => e.Extension).ToHashSet();
        if (active.Count == 0) return false;
        Apply(active, exe);
        return true;
    }

    private static string Backup(string ext) => Root + @"\AssociationBackup\" + ext;
    private static string OpenWith(string ext) => @"Software\Classes\" + ext + @"\OpenWithProgids";

    private static string? Read(RegistryKey root, string path, string name = "")
    {
        using var key = root.OpenSubKey(path);
        return key?.GetValue(name) as string;
    }

    /// <summary>Odczytuje jawny wybór użytkownika lub odziedziczone skojarzenie klasy.</summary>
    internal Entry[] List() => Extensions.Select(ext =>
    {
        string path = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext;
        string choice = Read(user, path + @"\UserChoiceLatest\ProgId", "ProgId")
            ?? Read(user, path + @"\UserChoice", "ProgId")
            ?? Read(classes, ext) ?? "";
        return new Entry(ext, Read(user, Formats, ext) == Id, choice, Read(user, Backup(ext), "ProgId"));
    }).ToArray();

    /// <summary>Pokazuje nazwę klasy, zachowując identyfikator w kopii.</summary>
    internal string Describe(string? id)
    {
        if (string.IsNullOrEmpty(id)) return Txt.Get("Message.NoEntry");
        if (IsOurs(id)) return Name;
        string? title = id.IndexOfAny(['\\', '/']) < 0 ? Read(classes, id) : null;
        return string.IsNullOrWhiteSpace(title) || title.StartsWith('@') ? id : title;
    }

    private static bool IsOurs(string id) => Id.Equals(id, StringComparison.OrdinalIgnoreCase);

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
    internal string[] Apply(ISet<string> selected, string exe)
    {
        var entries = List();
        var blocked = entries.Where(e => e.Enabled && !selected.Contains(e.Extension) && IsOurs(e.Current))
            .Select(e => e.Extension).ToArray();
        bool any = blocked.Length > 0 || Extensions.Any(selected.Contains);
        if (!any && !entries.Any(e => e.Enabled)) return blocked;
        if (Read(user, Registered, Name) is string other && other != Capabilities)
            throw new InvalidOperationException(Txt.Get("Message.AnotherProgramAlreadyUsesThisRegistration"));
        if (any)
        {
            if (!File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(exe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Txt.Get("Message.StartTheProgramFromItsExe"));
            Put(Handler, "", Txt.Get("Message.Image") + Name);
            Put(Command, "", $"\"{exe}\" \"%1\"");
            Put(Capabilities, "ApplicationName", Name);
            Put(Capabilities, "ApplicationDescription", Txt.Get("Message.BrowseAndEditPhotos"));
            Put(Registered, Name, Capabilities);
        }
        foreach (var e in entries)
        {
            string ext = e.Extension;
            if (selected.Contains(ext))
            {
                if (!e.Enabled && !IsOurs(e.Current))
                {
                    if (e.Previous != null && e.Previous != e.Current)
                        Put(Backup(ext), DateTime.UtcNow.Ticks.ToString(), e.Previous);
                    Put(Backup(ext), "ProgId", e.Current);
                }
                using var key = user.CreateSubKey(OpenWith(ext));
                key.SetValue(Id, Array.Empty<byte>(), RegistryValueKind.None);
                Put(Formats, ext, Id);
            }
            else if (e.Enabled && !IsOurs(e.Current))
            {
                Remove(OpenWith(ext), Id);
                Remove(Formats, ext);
            }
        }
        if (!any)
        {
            Remove(Registered, Name);
            Remove(Capabilities, "ApplicationName");
            Remove(Capabilities, "ApplicationDescription");
            Remove(Command, "");
            Remove(Handler, "");
        }
        return blocked;
    }

    /// <summary>Powiadamia Eksplorator o zmianie dostępnych aplikacji.</summary>
    [DllImport("shell32.dll")]
    internal static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
