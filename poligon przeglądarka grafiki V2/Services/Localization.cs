global using Txt = poligon_pezeglądarka_grafiki.Services.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Data;
using System.Windows.Markup;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Metadane pliku językowego i prawidłowe tłumaczenia bez tekstów zastępczych.</summary>
public sealed record LanguagePack(string Code, string Name, string Author, IReadOnlyDictionary<string,string> Entries);

/// <summary>Wczytuje zwykły tekst UTF-8. Dane z plików nigdy nie są interpretowane jako XAML.</summary>
public sealed class Localization : ObservableObject
{
    internal static readonly string[] Files = ["en-US.txt", "pl-PL.txt", "uk-UA.txt", "ja-JP.txt", "Template.txt"];
    internal static string OfficialFolder => Path.Combine(AppContext.BaseDirectory, "Languages");
    internal static string UserFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Poligon", "GrafikaV2", "Languages");
    private static readonly Lazy<Localization> Shared = new(() => new(OfficialFolder, null, "pl-PL"));
    internal static Localization Current => Shared.Value;

    private IReadOnlyDictionary<string,string> english = new Dictionary<string,string>();
    private IReadOnlyDictionary<string,string> active = new Dictionary<string,string>();
    public LanguagePack[] Languages { get; private set; } = [];
    public LanguagePack Selected { get; private set; } = null!;
    public List<string> Issues { get; } = [];
    public double Coverage => english.Count == 0 ? 0 : (double)Selected.Entries.Count / english.Count;
    internal IEnumerable<string> Missing => english.Keys.Except(active.Keys).Order(StringComparer.Ordinal);
    public string this[string key] => active.GetValueOrDefault(key) ?? english.GetValueOrDefault(key) ?? $"[{key}]";

    /// <summary>Odmiana liczebników całkowitych w nagłówku operacji grupowych.</summary>
    internal string PhotoCount(int count)
    {
        string form = Selected.Code.Split('-')[0].ToLowerInvariant() switch
        {
            "pl" when count == 1 => "One",
            "uk" when count % 10 == 1 && count % 100 != 11 => "One",
            "pl" or "uk" when count % 10 is >= 2 and <= 4 && count % 100 is not (>= 12 and <= 14) => "Few",
            "pl" or "uk" or "ja" => "Many",
            _ => count == 1 ? "One" : "Many"
        };
        string key = "UI.Photos" + form;
        if (!active.ContainsKey(key)) key = count == 1 ? "UI.PhotosOne" : "UI.PhotosMany";
        try { return string.Format(CultureInfo.CurrentCulture, this[key], count); }
        catch (FormatException) { return $"[{key}]"; }
    }

    internal Localization(string official, string? user, string code) => Reload(official, user, code);

    /// <summary>Podstawia wartości wyłącznie w miejscach przewidzianych przez wzorzec angielski.</summary>
    internal static string Get(string key, params object?[] args)
    {
        string value = Current[key];
        if (args.Length == 0) return value;
        try { return string.Format(CultureInfo.CurrentCulture, value, args); }
        catch (FormatException) { return $"[{key}]"; }
    }

    /// <summary>Pliki użytkownika o tym samym kodzie zastępują odpowiednie wpisy oficjalne.</summary>
    internal void Reload(string official, string? user, string code)
    {
        Issues.Clear();
        Dictionary<string,LanguagePack> packs = new(StringComparer.OrdinalIgnoreCase);
        var basis = Read(Path.Combine(official, "en-US.txt"), null);
        if (basis == null || basis.Code != "en-US" || !basis.Entries.ContainsKey("UI.Settings"))
            throw new InvalidDataException(Path.Combine(official, "en-US.txt"));
        english = basis.Entries;
        packs.Add(basis.Code, basis);
        foreach (var folder in new[] { official, user })
        {
            if (!Directory.Exists(folder)) continue;
            try
            {
                foreach (var path in Directory.EnumerateFiles(folder, "*.txt").Order(StringComparer.OrdinalIgnoreCase))
                {
                    if (Path.GetFileName(path) == "Template.txt" || path == Path.Combine(official, "en-US.txt")) continue;
                    var pack = Read(path, english);
                    if (pack == null) continue;
                    if (packs.TryGetValue(pack.Code, out var previous))
                    {
                        var merged = new Dictionary<string,string>(previous.Entries);
                        foreach (var pair in pack.Entries) merged[pair.Key] = pair.Value;
                        pack = pack with { Entries = merged };
                    }
                    packs[pack.Code] = pack;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Issues.Add(folder); }
        }
        english = packs["en-US"].Entries;
        Languages = packs.Values.OrderBy(p => p.Name).ToArray();
        Select(code);
    }

    internal void Select(string code)
    {
        Selected = Languages.FirstOrDefault(p => p.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
            ?? Languages.FirstOrDefault(p => p.Code.Equals(code.Split('-')[0], StringComparison.OrdinalIgnoreCase))
            ?? Languages.FirstOrDefault(p => p.Code.Split('-')[0].Equals(code.Split('-')[0], StringComparison.OrdinalIgnoreCase))
            ?? Languages.First(p => p.Code.Equals("en-US", StringComparison.OrdinalIgnoreCase));
        active = Selected.Entries;
        OnPropertyChanged("Item[]");
    }

    private static readonly Regex Slot = new(@"\{\d+(?::[^{}]+)?\}", RegexOptions.NonBacktracking);
    private static IEnumerable<string> Slots(string text) => Slot.Matches(text).Select(m => m.Value).Order();
    private LanguagePack? Read(string path, IReadOnlyDictionary<string,string>? reference)
    {
        try
        {
            if (new FileInfo(path).Length > 2_097_152) throw new InvalidDataException();
            var values = new Dictionary<string,string>();
            string section = "";
            foreach (var line in File.ReadLines(path, new UTF8Encoding(false, true)))
            {
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart()[0] is '#' or ';') continue;
                if (line.StartsWith('[') && line.EndsWith(']')) { section = line[1..^1].Trim(); continue; }
                int sep = line.IndexOf('=');
                if (sep <= 0) { Issues.Add(path); continue; }
                string key = section + "." + line[..sep].Trim();
                string value = line[(sep + 1)..].Replace("\\n", "\n").Replace("\\s", " ");
                if (string.IsNullOrWhiteSpace(value)) continue;
                if (section == "Language" && key is not ("Language.Name" or "Language.Code" or "Language.Author")) continue;
                if (section != "Language" && reference != null)
                {
                    if (!reference.TryGetValue(key, out var original)) continue;
                    if (!Slots(value).SequenceEqual(Slots(original)) || Slot.Replace(value, "").IndexOfAny(['{','}']) >= 0)
                    {
                        Issues.Add(path + " · " + key);
                        continue;
                    }
                }
                if (!values.TryAdd(key, value)) Issues.Add(path + " · " + key);
            }
            if (!values.Remove("Language.Name", out var name) || !values.Remove("Language.Code", out var code) ||
                !Regex.IsMatch(code, @"^[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8})*$")) throw new InvalidDataException();
            values.Remove("Language.Author", out var author);
            return new(code, name.Trim(), author ?? "—", values);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or DecoderFallbackException)
        {
            Issues.Add(path);
            return null;
        }
    }
}

/// <summary>Powiązanie jednokierunkowe reagujące na przełączenie słownika w działającym oknie.</summary>
public sealed class TextExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{key}]") { Source = Localization.Current, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
