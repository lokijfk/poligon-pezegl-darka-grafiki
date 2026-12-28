using Microsoft.Win32;
using System.IO;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Usuwa wyłącznie powiązania starego EXE z profilu użytkownika. Nie zapisuje wyboru domyślnego Windows.</summary>
internal sealed class LegacyAssociations(RegistryKey user, string exe)
{
    internal const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts";
    internal const string App = @"Applications\" + LegacyInstallation.Name + ".exe";
    internal const string Handler = @"Software\Classes\" + App;
    internal sealed record Entry(string Key, string Name, string Value, RegistryValueKind Kind, string? Order);

    private string? Read(string key, string name = "")
    {
        using var sub = user.OpenSubKey(key);
        return sub?.GetValue(name) as string;
    }

    /// <summary>Przy aktywnym skojarzeniu wymaga wcześniejszej decyzji w ustawieniach Windows.</summary>
    internal List<Entry> Scan()
    {
        var entries = new List<Entry>();
        string? command = Read(Handler + @"\shell\open\command");
        if (command != null && !string.Equals(command, $"\"{exe}\" \"%1\"", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Txt.Get("Message.OtherV1"));
        using var root = user.OpenSubKey(Explorer);
        var blocked = new List<string>();
        foreach (var ext in root?.GetSubKeyNames() ?? [])
        {
            if (!ext.StartsWith('.')) continue;
            string key = Explorer + "\\" + ext;
            string? id = Read(key + @"\UserChoiceLatest\ProgId", "ProgId") ?? Read(key + @"\UserChoice", "ProgId")
                ?? Read(@"Software\Classes\" + ext);
            if (string.Equals(id, App, StringComparison.OrdinalIgnoreCase)) blocked.Add(ext);
            Collect(key + @"\OpenWithList", (name, value) => name.Length == 1 &&
                string.Equals(value, Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase));
            foreach (var path in new[] { key, @"Software\Classes\" + ext })
                Collect(path + @"\OpenWithProgids", (name, _) => name.Equals(App, StringComparison.OrdinalIgnoreCase));
        }
        if (blocked.Count > 0) throw new InvalidOperationException(Txt.Get("Message.ChangeV1Defaults", string.Join(", ", blocked)));
        if (command != null)
        {
            Collect(Handler + @"\shell\open\command", (n, v) => n == "" && v == command);
            Collect(Handler + @"\DefaultIcon", (n, v) => n == "" && string.Equals(v.Trim('"'), exe, StringComparison.OrdinalIgnoreCase));
            Collect(Handler + @"\SupportedTypes", (n, _) => n.StartsWith('.'));
        }
        return entries;

        void Collect(string path, Func<string, string, bool> matches)
        {
            using var sub = user.OpenSubKey(path);
            if (sub == null) return;
            foreach (string name in sub.GetValueNames())
            {
                object? raw = sub.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (raw is not string && raw is not byte[] { Length: 0 }) continue;
                string value = raw as string ?? "";
                if (matches(name, value)) entries.Add(new(path, name, value, sub.GetValueKind(name), sub.GetValue("MRUList") as string));
            }
        }
    }

    /// <summary>Sprawdza ponownie wszystkie wartości tuż przed zapisem i porządkuje kolejność listy programów.</summary>
    internal void Remove(List<Entry> entries, Action finish)
    {
        if (!entries.SequenceEqual(Scan())) throw new IOException(Txt.Get("Message.OtherV1"));
        var removed = new Stack<Entry>();
        try
        {
            foreach (var item in entries)
            {
                using var sub = user.OpenSubKey(item.Key, true) ?? throw new IOException(item.Key);
                sub.DeleteValue(item.Name);
                removed.Push(item);
                if (item.Key.EndsWith(@"\OpenWithList") && sub.GetValue("MRUList") is string order)
                    sub.SetValue("MRUList", order.Replace(item.Name, "", StringComparison.OrdinalIgnoreCase));
            }
            RemoveEmptyKeys(entries);
            finish();
        }
        catch
        {
            foreach (var item in removed)
            {
                using var sub = user.CreateSubKey(item.Key);
                if (sub.GetValue(item.Name) != null) continue;
                sub.SetValue(item.Name, item.Kind is RegistryValueKind.Binary or RegistryValueKind.None
                    ? Array.Empty<byte>() : item.Value, item.Kind);
                if (item.Order != null) sub.SetValue("MRUList", item.Order);
            }
            throw;
        }
    }

    private void RemoveEmptyKeys(List<Entry> entries)
    {
        if (!entries.Any(e => e.Key.StartsWith(Handler + "\\"))) return;
        foreach (string suffix in new[] { @"\shell\open\command", @"\shell\open", @"\shell", @"\DefaultIcon", @"\SupportedTypes", "" })
        {
            string key = Handler + suffix;
            using (var sub = user.OpenSubKey(key))
                if (sub == null || sub.ValueCount != 0 || sub.SubKeyCount != 0) continue;
            user.DeleteSubKey(key, false);
        }
    }
}
