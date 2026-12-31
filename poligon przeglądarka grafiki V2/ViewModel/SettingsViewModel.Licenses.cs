using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Autorzy i warunki użycia składnika dostarczanego z programem lub środowiskiem.</summary>
public sealed record LicenseEntry(string Name, string Version, string Author, string License);

/// <summary>Oryginalny wpis z informacji licencyjnych producenta.</summary>
public sealed record LicenseNotice(string Component, string Text);

public sealed partial class SettingsViewModel
{
    /// <summary>Pakiety aplikacji, w tym zależności pośrednie. Wersje sprawdza test manifestu .deps.json.</summary>
    public IReadOnlyList<LicenseEntry> Packages { get; } =
    [
        new("bblanchon.PDFium.Win32", "162.0.8244", "Benoît Blanchon", "Apache-2.0 (NuGet)"),
        new("CommunityToolkit.Mvvm", "8.4.2", "Microsoft", "MIT"),
        new("Magick.NET-Q8-x64", "15.1.2", "Dirk Lemstra", "Apache-2.0"),
        new("Magick.NET.Core", "15.1.2", "Dirk Lemstra", "Apache-2.0"),
        new("MaterialDesignColors", "5.3.1", "James Willock", "MIT"),
        new("MaterialDesignThemes", "5.3.1", "James Willock", "MIT"),
        new("Microsoft.Xaml.Behaviors.Wpf", "1.1.142", "Microsoft", "MIT"),
        new("SharpCompress", "0.51.0", "Adam Hathcock", "MIT")
    ];

    /// <summary>Wersje silników pochodzą z dołączonych dystrybucji. Środowisko zależy od komputera.</summary>
    public IReadOnlyList<LicenseEntry> Components =>
    [
        new("ImageMagick", "7.1.2-37", "ImageMagick Studio LLC", "ImageMagick License"),
        new("PDFium", "8244", "The PDFium Authors", "BSD-3-Clause"),
        new(".NET Runtime", Environment.Version.ToString(), "Microsoft, .NET Foundation", "MIT"),
        new("WPF", typeof(Window).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? Environment.Version.ToString(), "Microsoft, .NET Foundation", "MIT"),
        new("SQLite (winsqlite3.dll)", SqliteVersion(), "D. Richard Hipp, SQLite", "Public domain")
    ];

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr sqlite3_libversion();

    private static string SqliteVersion()
    {
        try { return Marshal.PtrToStringAnsi(sqlite3_libversion()) ?? Txt.Get("UI.Unknown"); }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return Txt.Get("UI.Unknown");
        }
    }

    private IReadOnlyList<LicenseNotice>? notices;
    public IReadOnlyList<LicenseNotice>? Notices => notices;

    /// <summary>Indeksuje dokumenty przy pierwszym rozwinięciu sekcji, bez wypakowywania plików na dysk.</summary>
    [RelayCommand]
    private async Task LoadNoticesAsync()
    {
        if (notices != null) return;
        notices = await Task.Run(ReadNotices);
        OnPropertyChanged(nameof(Notices));
    }

    private static IReadOnlyList<LicenseNotice> ReadNotices()
    {
        var result = new List<LicenseNotice>();
        try
        {
            string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Magick.Notice.txt"));
            var headings = Regex.Matches(text, @"(?m)^\[\s*([^\r\n(]+?)\s+\(\d{4}-\d{2}-\d{2}\)");
            for (int i = 0; i < headings.Count; i++)
            {
                var heading = headings[i];
                int end = i + 1 == headings.Count ? text.Length : headings[i + 1].Index;
                result.Add(new("Magick.NET · " + heading.Groups[1].Value, text[heading.Index..end].Trim()));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            result.Add(new("Magick.Notice.txt", ex.Message));
        }
        try
        {
            using var zip = ZipFile.OpenRead(Path.Combine(AppContext.BaseDirectory, "PDFium.Licenses.zip"));
            long remaining = 8 * 1024 * 1024;
            foreach (var entry in zip.Entries.OrderBy(e => e.Name))
            {
                if (entry.Length == 0) continue;
                if ((remaining -= entry.Length) < 0) throw new InvalidDataException();
                using var input = new StreamReader(entry.Open());
                string text = input.ReadToEnd();
                if (entry.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
                    text = System.Net.WebUtility.HtmlDecode(Regex.Replace(text, "<[^>]*>", ""));
                result.Add(new("PDFium · " + entry.Name, text.Trim()));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            result.Add(new("PDFium.Licenses.zip", ex.Message));
        }
        return result;
    }

    /// <summary>Otwiera stronę wybranego pakietu albo lokalny dokument licencyjny z katalogu programu.</summary>
    [RelayCommand]
    private void OpenLicense(object? item)
    {
        string? target = item switch
        {
            LicenseEntry package when Packages.Contains(package) =>
                $"https://www.nuget.org/packages/{package.Name}/{package.Version}",
            "Magick.Notice.txt" or "PDFium.Licenses.zip" => Path.Combine(AppContext.BaseDirectory, (string)item),
            _ => null
        };
        if (target == null) return;
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            dialogs.Show(new(Txt.Get("UI.AboutLicenses"), ex.Message, error: true));
        }
    }
}
