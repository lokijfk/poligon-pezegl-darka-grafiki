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

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly BrokerIni settings;
    internal SettingsViewModel(BrokerIni settings) => this.settings = settings;

    public string ActualPath => Directory.GetCurrentDirectory();
    public string InstallPath => InstallationService.Target;
    public string Version => Assembly.GetExecutingAssembly().GetName().Version!.ToString();
    public string StatusVersion => System.Version.TryParse(settings.Version, out var installed) && installed.ToString() == Version
        ? $"Wersja: {Version} - posiadasz najnowszą wersję programu!"
        : $"Wersja: {Version} - program można zaktualizować!";

    public bool VisibleSeparator
    {
        get => !settings.VisibleToolBar;
    }

    public bool VisibleToolBar
    {
        get => settings.VisibleToolBar;
        set
        {
            if (SetProperty(settings.VisibleToolBar, value, settings, static (u, n) => u.VisibleToolBar = n))
                OnPropertyChanged(nameof(VisibleSeparator));
        }
    }


    public Brush DropCollor
    {
        get => settings.DropCollor;
        set => SetProperty(settings.DropCollor, value, settings, static (u, n) => u.DropCollor = n);
    }
    public bool VisibleStatusBar
    {
        get => settings.VisibleStatusBar;
        set => SetProperty(settings.VisibleStatusBar, value, settings, static (u, n) => u.VisibleStatusBar = n);
    }

    public bool VisibleFilesInTree
    {
        get => settings.VisibleFilesInTree;
        set => SetProperty(settings.VisibleFilesInTree, value, settings, static (u, n) => u.VisibleFilesInTree = n);
    }

    private bool canInstall;
    private bool canManage;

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

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private void Install() => MovingFilesUI();
    private bool CanInstall() => canInstall;
    private bool CanManage() => canManage;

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


    [RelayCommand(CanExecute = nameof(CanManage))]
    private void ShortcutCall() => InstallationService.CreateShortcut();

    [RelayCommand]
    private void OpenExplorer(string? path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path ?? InstallPath } }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Nie otwarto folderu"); }
    }
}
