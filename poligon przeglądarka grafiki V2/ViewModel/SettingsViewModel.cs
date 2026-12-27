using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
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
    internal SettingsViewModel(BrokerIni settings) => this.settings = settings;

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
        if (MessageBox.Show($"Przenieść zawartość folderu {target} poza plikami INI do Kosza?",
            "Odinstaluj", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            InstallationService.Uninstall();
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Odinstalowanie przerwane");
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
            MessageBox.Show(ex.Message, "Nie ukończono instalacji");
        }
    }

    /// <summary>Sprawdza inne instancje programu przed aktualizacją.</summary>
    [RelayCommand(CanExecute = nameof(CanManage))]
    private void Update()
    {
        using var current = Process.GetCurrentProcess();
        if (Process.GetProcessesByName(current.ProcessName).Any(p => p.Id != current.Id))
        {
            MessageBox.Show("Zamknij pozostałe instancje programu i ponów aktualizację.");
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
        catch (Exception ex) { MessageBox.Show(ex.Message, "Nie otwarto folderu"); }
    }
}
