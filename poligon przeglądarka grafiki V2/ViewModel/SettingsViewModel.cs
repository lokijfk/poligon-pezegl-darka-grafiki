using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
using System.Collections.ObjectModel;
using System.Diagnostics;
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
        LoadCacheOptions();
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
        if (dialogs.Show(new(Txt.Get("Message.RestoreDefaults"), Txt.Get("Message.DefaultFiltersSortingThemeAndToolbars") +
            Txt.Get("Message.ExclusionsWillBeClearedWatchedFolders"),
            Txt.Get("UI.Restore"))) == DialogChoice.Accept) await SaveAsync(true);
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
            FilterStatus = Txt.Get("Message.ChangesNotSaved") + ex.Message;
            return;
        }
        await RefreshSavedAsync(reset);
    }

    private async Task RefreshSavedAsync(bool reset)
    {
        LoadFilters();
        if (reset)
        {
            LoadCacheOptions();
            if (ThumbnailService.Disk is { } disk) await disk.ConfigureAsync(settings.ThumbnailPolicy);
            OnPropertyChanged(nameof(VisibleToolBar));
            OnPropertyChanged(nameof(VisibleSeparator));
            OnPropertyChanged(nameof(VisibleStatusBar));
            OnPropertyChanged(nameof(VisibleFilesInTree));
            OnPropertyChanged(nameof(FullscreenFitPercent));
            OnPropertyChanged(nameof(WheelChangesPhoto));
            OnPropertyChanged(nameof(SingleLineCaptions));
            OnPropertyChanged(nameof(ListIcons));
            OnPropertyChanged(nameof(ShowTransferProgress));
            OnPropertyChanged(nameof(TransferThreshold));
            OnPropertyChanged(nameof(ShowExifButton));
            OnPropertyChanged(nameof(SlideSeconds));
            OnPropertyChanged(nameof(RepeatSlides));
            OnPropertyChanged(nameof(AutoRotateExif));
            OnPropertyChanged(nameof(DropCollor));
        }
        FilterStatus = Txt.Get("Message.RefreshingFolders");
        await refresh(reset);
        FilterStatus = reset ? Txt.Get("Message.DefaultsRestored") : Txt.Get("Message.FiltersSaved");
    }

    /// <summary>Bieżący katalog roboczy procesu.</summary>
    public string ActualPath => Directory.GetCurrentDirectory();
    /// <summary>Katalog instalacji w profilu użytkownika.</summary>
    public string InstallPath => InstallationService.Target;
    /// <summary>Numer wersji uruchomionego zestawu.</summary>
    public string Version => InstallationService.Version;
    /// <summary>Wersja uruchomiona oraz stan instalacji w profilu.</summary>
    public string StatusVersion => InstallationService.Status();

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
    /// <summary>Zapisuje widoczność przycisku EXIF i AI po przełączeniu na pasku galerii.</summary>
    public bool ShowExifButton
    {
        get => settings.ShowExifButton;
        set => SetProperty(settings.ShowExifButton, value, settings, static (s, n) => s.ShowExifButton = n);
    }

    /// <summary>Widoczność paska stanu.</summary>
    public bool VisibleStatusBar
    {
        get => settings.VisibleStatusBar;
        set => SetProperty(settings.VisibleStatusBar, value, settings, static (u, n) => u.VisibleStatusBar = n);
    }

    /// <summary>Przełącza działanie rolki w pełnoekranowym podglądzie zdjęć.</summary>
    public bool WheelChangesPhoto
    {
        get => settings.WheelChangesPhoto;
        set => SetProperty(settings.WheelChangesPhoto, value, settings, static (s, n) => s.WheelChangesPhoto = n);
    }

    /// <summary>Rozmiar zdjęcia w trybie dopasowania, niezależny od skali 1:1.</summary>
    public int FullscreenFitPercent
    {
        get => settings.FullscreenFitPercent;
        set => SetProperty(settings.FullscreenFitPercent, value, settings, static (s, n) => s.FullscreenFitPercent = n);
    }

    public bool ShowTransferProgress
    {
        get => settings.ShowTransferProgress;
        set => SetProperty(settings.ShowTransferProgress, value, settings, static (s, n) => s.ShowTransferProgress = n);
    }

    public int TransferThreshold
    {
        get => settings.TransferThreshold;
        set => SetProperty(settings.TransferThreshold, Math.Max(1, value), settings, static (s, n) => s.TransferThreshold = n);
    }

    public bool ListIcons
    {
        get => settings.ListIcons;
        set => SetProperty(settings.ListIcons, value, settings, static (s, n) => s.ListIcons = n);
    }

    /// <summary>Wyświetlanie nazw z wielokropkiem zamiast zawijania.</summary>
    public bool SingleLineCaptions
    {
        get => settings.SingleLineCaptions;
        set => SetProperty(settings.SingleLineCaptions, value, settings, static (s, n) => s.SingleLineCaptions = n);
    }

    /// <summary>Liczba sekund na obejrzenie jednego zdjęcia.</summary>
    public int SlideSeconds
    {
        get => settings.SlideSeconds;
        set => SetProperty(settings.SlideSeconds, value, settings, static (s, n) => s.SlideSeconds = n);
    }

    /// <summary>Automatyczne powtarzanie pokazu.</summary>
    public bool RepeatSlides
    {
        get => settings.RepeatSlides;
        set => SetProperty(settings.RepeatSlides, value, settings, static (s, n) => s.RepeatSlides = n);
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
        bool installed = ProfileInstallation.Installed(InstallPath);
        OnPropertyChanged(nameof(InstallPath));
        OnPropertyChanged(nameof(CanMigrate));
        OnPropertyChanged(nameof(StatusVersion));
        canInstall = !installed && !InstallationService.RunningFromTarget;
        canManage = installed && !InstallationService.RunningFromTarget;
        InstallCommand.NotifyCanExecuteChanged();
        DeinstallCommand.NotifyCanExecuteChanged();
        UpdateCommand.NotifyCanExecuteChanged();
        ShortcutCallCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Instaluje program i uruchamia zainstalowaną kopię.</summary>
    [RelayCommand(CanExecute = nameof(CanInstall))]
    private void Install()
    {
        if (!OtherInstance()) ChooseInstallation(false);
    }
    /// <summary>Sprawdza dostępność instalacji.</summary>
    private bool CanInstall() => canInstall;
    /// <summary>Sprawdza dostępność aktualizacji, odinstalowania i tworzenia skrótu.</summary>
    private bool CanManage() => canManage;

    /// <summary>Prosi o potwierdzenie i usuwa instalację z zachowaniem plików INI.</summary>
    [RelayCommand(CanExecute = nameof(CanManage))]
    private void Deinstall()
    {
        string target = InstallPath;
        if (Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).Equals(target, StringComparison.OrdinalIgnoreCase)) return;
        if (OtherInstance()) return;
        if (dialogs.Show(new(Txt.Get("Message.UninstallApplication"), Txt.Get("Message.ApplicationFilesWillMoveToThe", target),
            Txt.Get("UI.Uninstall"), destructive: true)) != DialogChoice.Accept) return;
        try
        {
            InstallationService.Uninstall();
            RefreshCommands();
            dialogs.Show(new(Txt.Get("Message.ApplicationUninstalled"), Txt.Get("Message.ApplicationFilesRemovedFromUserProfile")));
        }
        catch (Exception ex)
        {
            dialogs.Show(new(Txt.Get("Message.UninstallInterrupted"), ex.Message, error: true));
        }
    }

    /// <summary>Kopiuje pliki i zapisuje numer wersji po udanej instalacji lub aktualizacji.</summary>
    private void MovingFilesUI(bool update = false, string? destination = null)
    {
        try
        {
            string target = destination ?? InstallPath;
            string oldIni = Path.Combine(InstallPath, BrokerFile.GetProjectName + ".ini");
            string ini = CanMigrate && File.Exists(oldIni) ? oldIni : settings.SettingsFile;
            string exe = InstallationService.Install(out string? previous, destination, ini);
            if (update) settings.Version = Version;
            RefreshCommands();
            if (update) dialogs.Show(new(Txt.Get("Message.UpdateComplete"),
                Txt.Get("Message.Version0InstalledToRevertClose", Version, previous)));
            if (!update)
            {
                FinishInstallation(exe, target);
                Application.Current.Shutdown();
            }
        }
        catch (Exception ex)
        {
            dialogs.Show(new(Txt.Get("Message.InstallationIncomplete"), ex.Message, error: true));
        }
    }

    /// <summary>Sprawdza inne instancje programu przed aktualizacją.</summary>
    [RelayCommand(CanExecute = nameof(CanManage))]
    private void Update()
    {
        if (!OtherInstance() && dialogs.Show(new(Txt.Get("Message.UpdateInstallation"),
            Txt.Get("Message.ConfirmPackageUpdate", StatusVersion),
            Txt.Get("Message.Update"))) == DialogChoice.Accept) MovingFilesUI(true);
    }

    /// <summary>Nie podmienia plików podczas pracy drugiej instancji.</summary>
    private bool OtherInstance()
    {
        using var current = Process.GetCurrentProcess();
        var processes = Process.GetProcessesByName(current.ProcessName);
        try
        {
            if (!processes.Any(p => p.Id != current.Id)) return false;
            dialogs.Show(new(Txt.Get("Message.ApplicationInstallation"), Txt.Get("Message.CloseOtherApplicationWindowsAndTry")));
            return true;
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }


    /// <summary>Tworzy na pulpicie skrót do zainstalowanego programu.</summary>
    [RelayCommand(CanExecute = nameof(CanCreateShortcut))]
    private void ShortcutCall()
    {
        try { InstallationService.CreateShortcut(); }
        catch (Exception ex) { dialogs.Show(new(Txt.Get("Message.ShortcutErrorTitle"), ex.Message, error: true)); }
    }

    private bool CanCreateShortcut() => InstallationService.Complete(InstallPath, BrokerFile.GetProjectName);

    /// <summary>Otwiera wskazany katalog lub folder instalacji w Eksploratorze plików.</summary>
    [RelayCommand]
    private void OpenExplorer(string? path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path ?? InstallPath } }); }
        catch (Exception ex) { dialogs.Show(new(Txt.Get("Message.CouldNotOpenFolder"), ex.Message, error: true)); }
    }
    /// <summary>Stosuje obrót i odbicie EXIF do miniatur i pełnego ekranu.</summary>
    public bool AutoRotateExif
    {
        get => settings.AutoRotateExif;
        set => SetProperty(settings.AutoRotateExif, value, settings, static (s, n) => s.AutoRotateExif = n);
    }

    private readonly IDialogService dialogs;
}
