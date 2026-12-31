using poligon_pezeglądarka_grafiki.Model.Interface;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Udostępnia ustawienia aplikacji jako właściwości powiązane z plikiem INI.</summary>
internal class BrokerIni //: IBrokerIni
{
    //interfejs  jest niepotrzebny, zastosowany do testowania DI, ale na razie nie widzę zastosowanie dla DI i na razie chyba odpuszczę  to rozwiązanie, ale zostawię ten interfejs na wszelki wypadek, może kiedyś się przyda

    //albo to zmienić na dictionary, albo dodać dictionary na inne pliki ini
    // a tu zostawić taki na tylko to 
    //na pewno dojedzie ini z kolorami ustawianymi przez urzytkownika 
    // i może drugi ze schematami bazy danych, co też będzie mógł modyfikować urzytkownik

    //dodać ładowanie default.ini z zasobów programu jak nie ma pliku ini w katalogu aplikacji
    /*
    string env = BrokerFile.GetUserAppDataPath;
    string PathToExe = Path.Combine(env, "poligon przeglądarka grafiki V2.exe");
    string PathToIco = Path.Combine(env, @"img\73042biohazard_109537(1).ico");
    */
    /// <summary>Konfiguracja używana przez bieżącą instancję.</summary>
    private readonly IniFile iniFile;
    internal string SettingsFile => iniFile.IniPath;
    internal string ImportV1(string path) => Services.LegacyInstallation.Import(path, iniFile);
    /// <summary>Wspólna instancja udostępniana modelom widoków.</summary>
    private static BrokerIni? brokerini;

    #region HEAD

    /// <summary>Ustala ścieżkę konfiguracji i wczytuje ustawienia użytkownika.</summary>
    public static IniFile LoadIni(string inis, string? previous = null)
    {
        // Menedżer plików może uruchomić podgląd z katalogu zdjęcia lub własnego katalogu.
        string local = Path.Combine((Application.Current as App)?.SettingsDirectory ?? AppContext.BaseDirectory, inis);
        var profile = Services.ProfileInstallation.Current;
        string folder = profile.Target;
        if (!Services.ProfileInstallation.Installed(folder))
            folder = File.Exists(Path.Combine(profile.Legacy, inis)) ? profile.Legacy : Path.GetDirectoryName(PhotoLibrary.DefaultPath)!;
        string path = File.Exists(local) ? local : Path.Combine(folder, inis);
        return LoadSettings(path, previous);
    }

    /// <summary>Przy pierwszym uruchomieniu uwzględnia poprzednią konfigurację i uzupełnia brakujące wartości domyślne.</summary>
    internal static IniFile LoadSettings(string path, string? previous, Func<bool>? darkPreference = null)
    {
        string defaults = Path.Combine(AppContext.BaseDirectory, "Config", "default.ini");
        bool firstRun = !File.Exists(path);
        var ini = new IniFile(firstRun && File.Exists(previous) ? previous : path);
        if (!bool.TryParse(ini.GetValue("Interface", nameof(SwitchToggleButton)), out _))
        {
            // Wybór systemowy rozstrzygamy przed zapisem nowego pliku, bez zmieniania importowanego INI.
            bool dark = darkPreference?.Invoke() ?? WindowsDarkMode();
            ini.ReadOnly = true;
            ini.SetValue("Interface", nameof(SwitchToggleButton), dark.ToString());
            ini.ReadOnly = false;
        }
        // Rozszerzamy wyłącznie fabryczny filtr starszej wersji, jeden raz na profil.
        string? revision = ini.GetValue("General", "ExtensionDefaultsVersion");
        if (string.IsNullOrEmpty(revision) || revision == "2")
        {
            ini.ReadOnly = firstRun;
            string? filter = ini.GetValue("General", nameof(Extension));
            if (filter == ".jpg,.jpeg,.bmp,.png,.webp,.avif,.tif,.tiff,.gif" ||
                (string.IsNullOrEmpty(revision) && filter == ".jpg,.jpeg,.bmp,.png,.webp,.avif"))
                ini.SetValue("General", nameof(Extension), DefaultExtensions);
            ini.SetValue("General", "ExtensionDefaultsVersion", "3");
            ini.ReadOnly = false;
        }
        if (File.Exists(defaults)) ini.ApplyDefaults(new IniFile(defaults));
        if (firstRun) ini.SaveAs(path);
        return ini;
    }

    /// <summary>Odczytuje motyw aplikacji bieżącego użytkownika. Przy braku ustawienia używa kremowego.</summary>
    private static bool WindowsDarkMode()
    {
        try
        {
            return Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", null) is 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>Dobiera plik INI do nazwy programu i uwzględnia poprzednią wersję.</summary>
    public static IniFile LoadIniProject()
    {
        const string oldName = "poligon pezeglądarka grafiki - AI CODEX";
        string previous = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            oldName, oldName + ".ini");
        return LoadIni(BrokerFile.GetProjectName + ".ini", previous);
    }
    /// <summary>Zwraca konfigurację lub wczytuje ją, jeśli nie jest dostępna.</summary>
    private IniFile GetIni()
    {
        if (iniFile == null)
        {
            //to przerobić, powinno być już lokalnie a nie w tools
            // tools należy rozłozyć na części składowe i usunąć
            return LoadIniProject();
        }
        return iniFile;
    }
    
    /// <summary>Zwraca wspólną instancję ustawień, tworząc ją przy pierwszym użyciu.</summary>
    public static BrokerIni GetBroker()
    {
        if(brokerini == null)
        {
            brokerini = new();
            return brokerini;
        }
        else
        {
            return brokerini;
        }
    }

    /// <summary>Wczytuje konfigurację aplikacji.</summary>
    public BrokerIni()
    {
        iniFile = GetIni();
    }
    #endregion HEAD


    #region Metody publiczne
    #region Global
    /// <summary>Numer wersji zapisany przy instalacji.</summary>
    public string Version
    {
        get => GetStringValue(GetCurrentMethod()) == string.Empty ? "0.0.0.0" : GetStringValue(GetCurrentMethod());
        set => SetStringValue(GetCurrentMethod(), value);
    }

    /// <summary>Rozszerzenia bez pustych wpisów i spacji, zapisane małymi literami.</summary>
    internal string[] ImageExtensions => Extension.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(e => e.ToLowerInvariant()).ToArray();

    internal const string DefaultExtensions = ".jpg,.jpeg,.bmp,.png,.webp,.avif,.tif,.tiff,.gif,.jfif,.jpe,.heic,.heif,.apng,.ico,.cur,.svg,.tga,.psd,.jxl,.dds,.hdr,.exr,.pcx,.ppm,.pgm,.pbm,.qoi,.cr2,.cr3,.nef,.arw,.dng,.orf,.raf,.rw2";

    /// <summary>Lista rozszerzeń plików rozdzielonych przecinkami.</summary>
    public string Extension
    {
        get => string.IsNullOrWhiteSpace(GetStringValue(nameof(Extension)))
            ? DefaultExtensions : GetStringValue(nameof(Extension));
        set => SetStringValue(GetCurrentMethod(), value);
    }

    #endregion Global


    /// <summary>Kod języka. Pusta wartość oznacza wybór na podstawie ustawień systemu.</summary>
    public string LanguageCode
    {
        get => GetStringValue(nameof(LanguageCode), "General");
        set => SetStringValue(nameof(LanguageCode), value, "General");
    }

    #region interface
    /// <summary>Uwzględnia orientację aparatu przy przeglądaniu. Domyślnie włączone także dla starszych INI.</summary>
    public bool AutoRotateExif
    {
        get => !bool.TryParse(GetStringValue(nameof(AutoRotateExif), "Interface"), out bool enabled) || enabled;
        set => SetBoolValue(nameof(AutoRotateExif), value, "Interface");
    }

    /// <summary>Pokazuje przycisk właściwości także w starszych konfiguracjach bez tego wpisu.</summary>
    public bool ShowExifButton
    {
        get => !bool.TryParse(GetStringValue(nameof(ShowExifButton), "Interface"), out bool visible) || visible;
        set => SetBoolValue(nameof(ShowExifButton), value, "Interface");
    }

    /// <summary>Widoczność paska narzędzi.</summary>
    public bool VisibleToolBar
    {
        get => GetBoolValue(GetCurrentMethod(), "Interface");
        set => SetBoolValue(GetCurrentMethod(), value, "Interface");
    }

    /// <summary>Widoczność paska stanu.</summary>
    public bool VisibleStatusBar
    {
        get => GetBoolValue(GetCurrentMethod(), "Interface");
        set => SetBoolValue(GetCurrentMethod(), value, "Interface");
    }

    internal Services.CachePolicy ThumbnailPolicy
    {
        get
        {
            bool Flag(string key) => !bool.TryParse(GetStringValue(key, "Thumbnails"), out bool value) || value;
            int Choice(string key, int fallback, params int[] choices) =>
                int.TryParse(GetStringValue(key, "Thumbnails"), out int n) && choices.Contains(n) ? n : fallback;
            return new(Flag("Enabled"), Choice("LimitMiB", 2048, 256, 512, 1024, 2048, 4096, 8192),
                Choice("Days", 90, 7, 30, 90, 180, 365), Flag("Evict"), Flag("Missing"));
        }
        set
        {
            iniFile.Update(copy =>
            {
                copy.SetValue("Thumbnails", "Enabled", value.Enabled.ToString());
                copy.SetValue("Thumbnails", "LimitMiB", value.LimitMiB.ToString());
                copy.SetValue("Thumbnails", "Days", value.Days.ToString());
                copy.SetValue("Thumbnails", "Evict", value.Evict.ToString());
                copy.SetValue("Thumbnails", "Missing", value.Missing.ToString());
            });
        }
    }

    /// <summary>Pokazuje okno operacji na plikach i katalogach.</summary>
    public bool ShowTransferProgress
    {
        get => !bool.TryParse(GetStringValue(nameof(ShowTransferProgress), "Interface"), out bool show) || show;
        set => SetBoolValue(nameof(ShowTransferProgress), value, "Interface");
    }

    /// <summary>Minimalna liczba plików potrzebna do pokazania okna postępu.</summary>
    public int TransferThreshold
    {
        get => int.TryParse(GetStringValue(nameof(TransferThreshold), "Interface"), out int count) && count > 0 ? count : 2;
        set => SetIntValue(nameof(TransferThreshold), Math.Max(1, value), "Interface");
    }

    /// <summary>Wczytuje listę z ikonami formatów bez tworzenia miniatur.</summary>
    internal bool ListIcons
    {
        get => bool.TryParse(GetStringValue(nameof(ListIcons), "Interface"), out bool enabled) && enabled;
        set => SetBoolValue(nameof(ListIcons), value, "Interface");
    }

    internal string ListColumns
    {
        get => GetStringValue(nameof(ListColumns), "Interface");
        set => SetStringValue(nameof(ListColumns), value, "Interface");
    }

    /// <summary>Skraca długie podpisy do jednego wiersza pod miniaturą.</summary>
    public bool SingleLineCaptions
    {
        get => bool.TryParse(GetStringValue(nameof(SingleLineCaptions), "Interface"), out bool enabled) && enabled;
        set => SetBoolValue(nameof(SingleLineCaptions), value, "Interface");
    }

    /// <summary>Czas prezentacji zdjęcia po zakończeniu odczytu.</summary>
    public int SlideSeconds
    {
        get => int.TryParse(GetStringValue(nameof(SlideSeconds), "Interface"), out int seconds)
            && seconds is >= 1 and <= 60 ? seconds : 5;
        set => SetIntValue(nameof(SlideSeconds), Math.Clamp(value, 1, 60), "Interface");
    }

    /// <summary>Powrót do początku listy po ostatnim slajdzie.</summary>
    public bool RepeatSlides
    {
        get => bool.TryParse(GetStringValue(nameof(RepeatSlides), "Interface"), out bool repeat) && repeat;
        set => SetBoolValue(nameof(RepeatSlides), value, "Interface");
    }

    /// <summary>Rolka zmienia zdjęcia na pełnym ekranie, a z Ctrl reguluje skalę.</summary>
    public bool WheelChangesPhoto
    {
        get => bool.TryParse(GetStringValue(nameof(WheelChangesPhoto), "Interface"), out bool enabled) && enabled;
        set => SetBoolValue(nameof(WheelChangesPhoto), value, "Interface");
    }

    /// <summary>Procent dostępnej szerokości i wysokości przy dopasowaniu zdjęcia do ekranu.</summary>
    public int FullscreenFitPercent
    {
        get => int.TryParse(GetStringValue(nameof(FullscreenFitPercent), "Interface"), out int value)
            && value is >= 50 and <= 100 ? value : 95;
        set => SetIntValue(nameof(FullscreenFitPercent), Math.Clamp(value, 50, 100), "Interface");
    }

    /// <summary>Sprawdza wydania bez pobierania paczki podczas uruchamiania programu.</summary>
    public bool CheckOnStartup
    {
        get => !bool.TryParse(GetStringValue(nameof(CheckOnStartup)), out bool enabled) || enabled;
        set => SetBoolValue(nameof(CheckOnStartup), value);
    }

    /// <summary>Widoczność liczby obrazów przy nazwach katalogów.</summary>
    public bool VisibleFilesInTree
    {
        get => !bool.TryParse(GetStringValue(nameof(VisibleFilesInTree), "Interface"), out bool visible) || visible;
        set => SetBoolValue(GetCurrentMethod(), value, "Interface");
    }

    /// <summary>Wczytuje także starsze listy ścieżek oddzielone średnikami.</summary>
    internal string[] Exclusions(string key)
    {
        string raw = iniFile.GetValue("Folders", key);
        if (!raw.StartsWith('['))
            return raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        try
        {
            return JsonSerializer.Deserialize<string[]>(raw)?
                .Where(path => !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path)).ToArray() ?? [];
        }
        catch (JsonException) { return []; }
    }

    /// <summary>Określa, czy ukrywać gałęzie bez zdjęć.</summary>
    internal bool HideEmpty => bool.TryParse(iniFile.GetValue("Interface", "OnlyFoldersWithFiles"), out bool hide) && hide;

    /// <summary>Tworzy migawkę reguł do bezpiecznego odczytu poza wątkiem interfejsu.</summary>
    internal BrowsingFilter Filter => new(ImageExtensions, Exclusions("PathFolderExcluded"), Exclusions("PathFileExcluded"), HideEmpty);

    /// <summary>Zapisuje reguły przeglądania, zachowując średniki i znaki narodowe w ścieżkach.</summary>
    internal void SaveFilter(string extensions, bool hideEmpty, IEnumerable<string> folders, IEnumerable<string> files)
    {
        string normalized = BrowsingFilter.NormalizeExtensions(extensions);
        iniFile.Update(copy =>
        {
            copy.SetValue("General", "Extension", normalized);
            copy.SetValue("Interface", "OnlyFoldersWithFiles", hideEmpty.ToString());
            copy.SetValue("Folders", "PathFolderExcluded", JsonSerializer.Serialize(folders));
            copy.SetValue("Folders", "PathFileExcluded", JsonSerializer.Serialize(files));
        });
    }

    /// <summary>Przywraca preferencje z konfiguracji dostarczonej z programem, zachowując katalogi użytkownika i geometrię okna.</summary>
    internal void RestorePreferences()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Config", "default.ini");
        if (!File.Exists(path)) throw new FileNotFoundException(Txt.Get("Message.MissingConfigDefaultIni"));
        var defaults = new IniFile(path) { ReadOnly = true };
        defaults.SetValue("Interface", nameof(SwitchToggleButton), WindowsDarkMode().ToString());
        iniFile.Update(copy =>
        {
            foreach (string section in new[] { "Interface", "Sortowanie", "Color", "Thumbnails" })
            {
                var values = defaults.GetSection(section) ?? throw new IOException(Txt.Get("Message.MissingSection0InTheDefault", section));
                foreach (var (key, value) in values) copy.SetValue(section, key, value);
            }
            copy.SetValue("General", "Extension", BrowsingFilter.NormalizeExtensions(defaults.GetValue("General", "Extension")));
            copy.SetValue("Folders", "PathFolderExcluded", "[]");
            copy.SetValue("Folders", "PathFileExcluded", "[]");
            copy.SetValue("Interface", "OnlyFoldersWithFiles", defaults.GetValue("Interface", "OnlyFoldersWithFiles"));
        });
    }

    #endregion interface

    #region Tree 
    /// <summary>Ścieżki korzeni drzewa oddzielone średnikami.</summary>
    public string PathFolderTree
    {
        get => GetStringValue(GetCurrentMethod(), "Folders");
        set => SetStringValue(GetCurrentMethod(), value, "Folders");
    }

    /// <summary>Zapisane ścieżki wykluczonych katalogów.</summary>
    public string PathFolderExcluded
    {
        get => GetStringValue(GetCurrentMethod(), "Folders");
        set => SetStringValue(GetCurrentMethod(), value, "Folders");
    }

    /// <summary>Ścieżka ostatnio wybranego katalogu.</summary>
    public string SelectedPathFolderTree
    {
        get => GetStringValue(GetCurrentMethod(), "Folders");
        set => SetStringValue(GetCurrentMethod(), value, "Folders");
    }

    /// <summary>Identyfikator ostatniego widoku plików.</summary>
    public string SelectedView
    {
        get => GetStringValue(GetCurrentMethod(), "Interface");
        set => SetStringValue(GetCurrentMethod(), value, "Interface");
    }

    #endregion Tree

    #region Collor and switch
    /// <summary>Zapisany kolor podstawowy motywu.</summary>
    public Color PrimaryColor
    {
        get
        {
            string name = GetStringValue(GetCurrentMethod());
            if (name == null) return new Color();
            System.Drawing.Color col = System.Drawing.Color.FromName(GetStringValue(GetCurrentMethod()));
            return new Color() { A = col.A, R = col.R, G = col.G, B = col.B };
        }
        set { SetStringValue(GetCurrentMethod(), value.ToString()); }
    }

    /// <summary>Zapisany kolor dodatkowy motywu.</summary>
    public Color SecondaryColor
    {
        get
        {
            string name = GetStringValue(GetCurrentMethod());
            if (name == null) return new Color();
            System.Drawing.Color col = System.Drawing.Color.FromName(GetStringValue(GetCurrentMethod()));
            return new Color() { A = col.A, R = col.R, G = col.G, B = col.B };
        }
        set { SetStringValue(GetCurrentMethod(), value.ToString()); }
    }


    /// <summary>Stan przełącznika ciemnego motywu.</summary>
    public bool SwitchToggleButton
    {
        get => bool.TryParse(GetStringValue(nameof(SwitchToggleButton), "Interface"), out bool dark) ? dark : WindowsDarkMode();
        set => SetBoolValue(GetCurrentMethod(), value, "Interface");
    }

    #endregion Collor and switch

    #region Window

    /// <summary>Położenie górnej krawędzi okna.</summary>
    public double WindowTop
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 5 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }


    /// <summary>Położenie lewej krawędzi okna.</summary>
    public double WindowLeft
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 5 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }



    /// <summary>Wysokość okna.</summary>
    public double WindowHeight
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 450 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }

    /// <summary>Szerokość okna.</summary>
    public double WindowWidth
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 800 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }


    /// <summary>Stan okna odczytany jako wartość wyliczenia WPF.</summary>
    public WindowState CurMainWindowState
    {
        get => GetStringValue(GetCurrentMethod(), "Window") == string.Empty ? WindowState.Normal : Enum.Parse<WindowState>(GetStringValue(GetCurrentMethod(), "Window"), true);
        /*get {
            if (GetStringValue(GetCurrentMethod(), "Window") != string.Empty)
           return (WindowState)Enum.Parse(typeof(WindowState), GetStringValue(GetCurrentMethod(), "Window"), true);
            else return WindowState.Normal;

        }//*/
        set => SetStringValue(GetCurrentMethod(), value.ToString(), "Window");
    }

    /// <summary>Tekstowa reprezentacja stanu okna.</summary>
    public string CurMainWindowStateString
    {
        get => GetStringValue(GetCurrentMethod(), "Window");
        set => SetStringValue(GetCurrentMethod(), value, "Window");
    }

    /// <summary>Szerokość sprzed maksymalizacji.</summary>
    public double LastWidth
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 800 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }

    /// <summary>Wysokość sprzed maksymalizacji.</summary>
    public double LastHeihgt
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 450 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }

    /// <summary>Położenie lewej krawędzi sprzed maksymalizacji.</summary>
    public double LastLeft
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 5 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }

    /// <summary>Położenie górnej krawędzi sprzed maksymalizacji.</summary>
    public double LastTop
    {
        get => GetDoubleValue(GetCurrentMethod(), "Window") == 0 ? 5 : GetDoubleValue(GetCurrentMethod(), "Window");
        set => SetDoubleValue(GetCurrentMethod(), value, "Window");
    }
    #endregion Window

    #region sortowanie

    /// <summary>Kryterium sortowania zdjęć.</summary>
    public string Sortowaniekryterium
    {
        get => GetStringValue(GetCurrentMethod(), "Sortowanie") == string.Empty ? "Nazwa" : GetStringValue(GetCurrentMethod(), "Sortowanie");
        set => SetStringValue(GetCurrentMethod(), value, "Sortowanie");
    }

    /// <summary>Kierunek sortowania zdjęć.</summary>
    public string Sortowaniekierunek
    {
        get => GetStringValue(GetCurrentMethod(), "Sortowanie") == string.Empty ? "Rosnąco" : GetStringValue(GetCurrentMethod(), "Sortowanie");
        set => SetStringValue(GetCurrentMethod(), value, "Sortowanie");
    }

    /// <summary>Pędzel podświetlenia celu przeciągania z domyślnym kolorem dla brakującego lub błędnego wpisu.</summary>
    public Brush DropCollor
    {
        get
        {
            string color = GetStringValue(GetCurrentMethod(), "Color");
            if (!string.IsNullOrWhiteSpace(color))
            {
                try
                {
                    if (new BrushConverter().ConvertFrom(color) is Brush brush) return brush;
                }
                catch (FormatException) { }
                catch (NotSupportedException) { }
            }
            return new SolidColorBrush(Color.FromRgb(0x45, 0x9c, 0xfc));
        }
        set => SetStringValue(GetCurrentMethod(), value.ToString(), "Color");            
    }

    #endregion

    #endregion Metody publiczne

    #region Metordy dostępowe prywatne

    /// <summary>Wyznacza nazwę klucza na podstawie właściwości wywołującej.</summary>
    private static string GetCurrentMethod([CallerMemberName] string property = "") => property;

    /// <summary>Odczytuje liczbę całkowitą.</summary>
    private int GetIntValue(string met) => iniFile.GetIniValue("General", met);
    /// <summary>Odczytuje liczbę całkowitą ze wskazanej sekcji.</summary>
    private int GetIntValue(string met, string sec) => iniFile.GetIniValue(sec, met);
    /// <summary>Odczytuje liczbę zmiennoprzecinkową.</summary>
    private Double GetDoubleValue(string met, string sec) => iniFile.GetDoubleValue(sec, met);
    /// <summary>Zapisuje liczbę całkowitą.</summary>
    private void SetIntValue(string met, int val) => iniFile.SetValue("General", met, val.ToString());
    /// <summary>Zapisuje liczbę całkowitą we wskazanej sekcji.</summary>
    private void SetIntValue(string met, int val, string sec) => iniFile.SetValue(sec, met, val.ToString());
    /// <summary>Zapisuje liczbę zmiennoprzecinkową.</summary>
    private void SetDoubleValue(string met, double val, string sec) => iniFile.SetValue(sec, met, val.ToString());
    /// <summary>Odczytuje ustawienie logiczne.</summary>
    private bool GetBoolValue(string met) => iniFile.GetBoolValue("General", met);
    /// <summary>Odczytuje ustawienie logiczne ze wskazanej sekcji.</summary>
    private bool GetBoolValue(string met, string sec) => iniFile.GetBoolValue(sec, met);
    /// <summary>Zapisuje ustawienie logiczne.</summary>
    private void SetBoolValue(string met, bool val) => iniFile.SetValue("General", met, val.ToString());
    /// <summary>Zapisuje ustawienie logiczne we wskazanej sekcji.</summary>
    private void SetBoolValue(string met, bool val, string sec) => iniFile.SetValue(sec, met, val.ToString());
    /// <summary>Odczytuje ustawienie tekstowe.</summary>
    private string GetStringValue(string met) => iniFile.GetStringValue("General", met);
    /// <summary>Odczytuje tekst ze wskazanej sekcji.</summary>
    private string GetStringValue(string met, string sec) => iniFile.GetStringValue(sec, met);
    /// <summary>Zapisuje ustawienie tekstowe.</summary>
    private void SetStringValue(string met, string val) => iniFile.SetValue("General", met, val);
    /// <summary>Zapisuje tekst we wskazanej sekcji.</summary>
    private void SetStringValue(string met, string val, string sec) => iniFile.SetValue(sec, met, val);

    #endregion Metordy dostępowe prywatne
}
