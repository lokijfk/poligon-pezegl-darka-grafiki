using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Udostępnia ustawienia interfejsu i polecenia zarządzania instalacją.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    /// <summary>Źródło ustawień użytkownika.</summary>
    private readonly BrokerIni settings;
    /// <summary>Wiąże panel preferencji z konfiguracją programu.</summary>
    internal SettingsViewModel(BrokerIni settings, Func<bool, Task> refresh, IDialogService? dialogs = null)
    {
        this.dialogs = dialogs ?? new DialogService();
        this.settings = settings;
        this.refresh = refresh;
        LoadFilters();
    }

    /// <summary>Odświeża drzewo, a po resecie także motyw i sortowanie.</summary>
    private readonly Func<bool, Task> refresh;

    /// <summary>Lista rozszerzeń edytowana przed zatwierdzeniem.</summary>
    [ObservableProperty] private string extensionText = string.Empty;
    /// <summary>Ukrywa gałęzie bez pasujących zdjęć.</summary>
    [ObservableProperty] private bool hideEmpty;
    /// <summary>Komunikat o walidacji lub wyniku zapisu.</summary>
    [ObservableProperty] private string filterStatus = string.Empty;
    /// <summary>Katalogi wyłączone razem z całą zawartością.</summary>
    public ObservableCollection<string> ExcludedFolders { get; } = [];
    /// <summary>Wykluczenia poszczególnych zdjęć według pełnej ścieżki.</summary>
    public ObservableCollection<string> ExcludedFiles { get; } = [];

    /// <summary>Usuwa komunikat o zapisie po zmianie listy formatów.</summary>
    partial void OnExtensionTextChanged(string value) => FilterStatus = string.Empty;

    /// <summary>Usuwa komunikat po zmianie widoczności pustych gałęzi.</summary>
    partial void OnHideEmptyChanged(bool value) => FilterStatus = string.Empty;

    /// <summary>Przywraca ostatnio zapisane wartości formularza.</summary>
    [RelayCommand]
    private void LoadFilters()
    {
        ExtensionText = settings.Extension;
        HideEmpty = settings.HideEmpty;
        ExcludedFolders.Clear();
        ExcludedFiles.Clear();
        foreach (var path in settings.Exclusions("PathFolderExcluded")) ExcludedFolders.Add(path);
        foreach (var path in settings.Exclusions("PathFileExcluded")) ExcludedFiles.Add(path);
        FilterStatus = string.Empty;
    }

    /// <summary>Dodaje pełne ścieżki, pomijając powtarzające się wpisy.</summary>
    internal void Exclude(IEnumerable<string> paths, bool folders)
    {
        var list = folders ? ExcludedFolders : ExcludedFiles;
        foreach (var path in paths)
        {
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (!list.Contains(full, StringComparer.OrdinalIgnoreCase)) list.Add(full);
        }
        FilterStatus = string.Empty;
    }

    /// <summary>Przywraca katalog do przeglądania po zatwierdzeniu formularza.</summary>
    [RelayCommand]
    private void IncludeFolder(string path)
    {
        ExcludedFolders.Remove(path);
        FilterStatus = string.Empty;
    }

    /// <summary>Przywraca plik do przeglądania po zatwierdzeniu formularza.</summary>
    [RelayCommand]
    private void IncludeFile(string path)
    {
        ExcludedFiles.Remove(path);
        FilterStatus = string.Empty;
    }

    /// <summary>Sprawdza i zapisuje wszystkie filtry jako jedną zmianę.</summary>
    [RelayCommand]
    private Task ApplyFiltersAsync() => SaveAsync(false);

    /// <summary>Pyta o zgodę na przywrócenie preferencji z pliku domyślnego.</summary>
    [RelayCommand]
    private async Task ResetPreferencesAsync()
    {
        if (dialogs.Show(new("Przywrócić ustawienia?", "Przywrócone zostaną domyślne filtry, sortowanie, motyw i paski interfejsu. " +
            "Wykluczenia zostaną wyczyszczone. Lista przeglądanych katalogów, położenie okna i pliki pozostaną bez zmian.",
            "Przywróć")) == DialogChoice.Accept) await SaveAsync(true);
    }

    /// <summary>Aktualizuje widoki dopiero po poprawnym zapisie pliku INI.</summary>
    internal async Task SaveAsync(bool reset)
    {
        try
        {
            if (reset) settings.RestorePreferences();
            else settings.SaveFilter(ExtensionText, HideEmpty, ExcludedFolders, ExcludedFiles);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            FilterStatus = "Nie zapisano zmian. " + ex.Message;
            return;
        }
        LoadFilters();
        if (reset)
        {
            OnPropertyChanged(nameof(VisibleToolBar));
            OnPropertyChanged(nameof(VisibleSeparator));
            OnPropertyChanged(nameof(VisibleStatusBar));
            OnPropertyChanged(nameof(VisibleFilesInTree));
            OnPropertyChanged(nameof(FullscreenFitPercent));
            OnPropertyChanged(nameof(AutoRotateExif));
            OnPropertyChanged(nameof(DropCollor));
        }
        FilterStatus = "Odświeżanie katalogów…";
        await refresh(reset);
        FilterStatus = reset ? "Przywrócono ustawienia domyślne." : "Filtry zostały zapisane.";
    }

    /// <summary>Bieżący katalog roboczy procesu.</summary>
    public string ActualPath => Directory.GetCurrentDirectory();
    /// <summary>Katalog instalacji w profilu użytkownika.</summary>
    public string InstallPath => InstallationService.Target;
    /// <summary>Numer wersji uruchomionego zestawu.</summary>
    public string Version => Assembly.GetExecutingAssembly().GetName().Version!.ToString();
    /// <summary>Komunikat porównujący wersję programu z wersją zapisaną w ustawieniach.</summary>
    public string StatusVersion => System.Version.TryParse(settings.Version, out var installed) && installed.ToString() == Version
        ? $"Wersja: {Version} - posiadasz najnowszą wersję programu!"
        : $"Wersja: {Version} - program można zaktualizować!";

    /// <summary>Widoczność separatora po ukryciu paska narzędzi.</summary>
    public bool VisibleSeparator
    {
        get => !settings.VisibleToolBar;
    }

    /// <summary>Widoczność paska narzędzi.</summary>
    public bool VisibleToolBar
    {
        get => settings.VisibleToolBar;
        set
        {
            if (SetProperty(settings.VisibleToolBar, value, settings, static (u, n) => u.VisibleToolBar = n))
                OnPropertyChanged(nameof(VisibleSeparator));
        }
    }


    /// <summary>Kolor wyróżnienia katalogu podczas przeciągania.</summary>
    public Brush DropCollor
    {
        get => settings.DropCollor;
        set => SetProperty(settings.DropCollor, value, settings, static (u, n) => u.DropCollor = n);
    }
    /// <summary>Widoczność paska stanu.</summary>
    public bool VisibleStatusBar
    {
        get => settings.VisibleStatusBar;
        set => SetProperty(settings.VisibleStatusBar, value, settings, static (u, n) => u.VisibleStatusBar = n);
    }

    /// <summary>Rozmiar zdjęcia w trybie dopasowania, niezależny od skali 1:1.</summary>
    public int FullscreenFitPercent
    {
        get => settings.FullscreenFitPercent;
        set => SetProperty(settings.FullscreenFitPercent, value, settings, static (s, n) => s.FullscreenFitPercent = n);
    }

    /// <summary>Widoczność liczników zdjęć w drzewie.</summary>
    public bool VisibleFilesInTree
    {
        get => settings.VisibleFilesInTree;
        set => SetProperty(settings.VisibleFilesInTree, value, settings, static (u, n) => u.VisibleFilesInTree = n);
    }

    /// <summary>Dostępność pierwszej instalacji.</summary>
    private bool canInstall;
    /// <summary>Dostępność poleceń obsługi istniejącej instalacji.</summary>
    private bool canManage;

    /// <summary>Sprawdza katalog docelowy i odświeża stan przycisków.</summary>
    [RelayCommand]
    private void RefreshCommands()
    {
        bool installed = Directory.Exists(InstallPath) && Directory.EnumerateFiles(InstallPath).Skip(1).Any();
        canInstall = !installed && !InstallationService.RunningFromTarget;
        canManage = installed && !InstallationService.RunningFromTarget;
        InstallCommand.NotifyCanExecuteChanged();
        DeinstallCommand.NotifyCanExecuteChanged();
        UpdateCommand.NotifyCanExecuteChanged();
        ShortcutCallCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Instaluje program i uruchamia zainstalowaną kopię.</summary>
    [RelayCommand(CanExecute = nameof(CanInstall))]
    private void Install() => MovingFilesUI();
    /// <summary>Sprawdza dostępność instalacji.</summary>
    private bool CanInstall() => canInstall;
    /// <summary>Sprawdza dostępność aktualizacji, odinstalowania i tworzenia skrótu.</summary>
    private bool CanManage() => canManage;

    /// <summary>Prosi o potwierdzenie i usuwa instalację z zachowaniem plików INI.</summary>
    [RelayCommand(CanExecute = nameof(CanManage))]
    private void Deinstall()
    {
        string target = BrokerFile.GetUserAppDataPath;
        if (Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).Equals(target, StringComparison.OrdinalIgnoreCase)) return;
        if (dialogs.Show(new("Odinstalować program?", $"Zawartość folderu trafi do Kosza. Pliki INI pozostaną na miejscu.\n\n{target}",
            "Odinstaluj", destructive: true)) != DialogChoice.Accept) return;
        try
        {
            InstallationService.Uninstall();
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            dialogs.Show(new("Odinstalowanie przerwane", ex.Message, error: true));
        }
    }

    /// <summary>Kopiuje pliki i zapisuje numer wersji po udanej instalacji lub aktualizacji.</summary>
    private void MovingFilesUI(bool update = false)
    {
        try
        {
            string target = BrokerFile.GetUserAppDataPath;
            string exe = InstallationService.Install();
            settings.Version = Version;
            OnPropertyChanged(nameof(StatusVersion));
            if (!update)
            {
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = target });
                Application.Current.Shutdown();
            }
        }
        catch (Exception ex)
        {
            dialogs.Show(new("Nie ukończono instalacji", ex.Message, error: true));
        }
    }

    /// <summary>Sprawdza inne instancje programu przed aktualizacją.</summary>
    [RelayCommand(CanExecute = nameof(CanManage))]
    private void Update()
    {
        using var current = Process.GetCurrentProcess();
        if (Process.GetProcessesByName(current.ProcessName).Any(p => p.Id != current.Id))
        {
            dialogs.Show(new("Aktualizacja programu", "Zamknij pozostałe okna programu i ponów aktualizację."));
            return;
        }
        MovingFilesUI(true);
    }


    /// <summary>Tworzy na pulpicie skrót do zainstalowanego programu.</summary>
    [RelayCommand(CanExecute = nameof(CanManage))]
    private void ShortcutCall() => InstallationService.CreateShortcut();

    /// <summary>Otwiera wskazany katalog lub folder instalacji w Eksploratorze plików.</summary>
    [RelayCommand]
    private void OpenExplorer(string? path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path ?? InstallPath } }); }
        catch (Exception ex) { dialogs.Show(new("Nie otwarto folderu", ex.Message, error: true)); }
    }
    /// <summary>Stosuje obrót i odbicie EXIF do miniatur i pełnego ekranu.</summary>
    public bool AutoRotateExif
    {
        get => settings.AutoRotateExif;
        set => SetProperty(settings.AutoRotateExif, value, settings, static (s, n) => s.AutoRotateExif = n);
    }

    private readonly IDialogService dialogs;
}
