using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class SettingsViewModel
{
    private ReleaseInfo? release;
    private byte[]? package;

    /// <summary>Zgoda na samo sprawdzanie dostępności przy starcie głównego okna.</summary>
    public bool CheckOnStartup
    {
        get => settings.CheckOnStartup;
        set => SetProperty(settings.CheckOnStartup, value, settings, static (s, v) => s.CheckOnStartup = v);
    }

    /// <summary>Status widoczny wyłącznie w ustawieniach, także przy braku sieci.</summary>
    [ObservableProperty] private string updateStatus = "";
    [ObservableProperty] private bool updateError;

    private void ShowUpdateError(string message)
    {
        UpdateError = true;
        UpdateStatus = message;
    }
    /// <summary>Opis zmian pobrany jako zwykły tekst.</summary>
    [ObservableProperty] private string releaseNotes = "";
    /// <summary>Treść podpowiedzi przy ikonie ustawień.</summary>
    [ObservableProperty] private string settingsHint = Txt.Get("UI.Settings");
    /// <summary>Znacznik na kole zębatym i w nagłówku ustawień.</summary>
    [ObservableProperty] private bool updateAvailable;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckUpdatesCommand), nameof(DownloadUpdateCommand), nameof(StartUpdateCommand))]
    private bool updateBusy;

    private bool CanCheck() => !UpdateBusy;
    private bool CanDownload() => !UpdateBusy && release != null && package == null;
    private bool CanStart() => !UpdateBusy && package != null;

    /// <summary>Nie otwiera okien ani nie pobiera programu, również przy błędzie połączenia.</summary>
    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckUpdatesAsync(CancellationToken token)
    {
        UpdateBusy = true;
        UpdateError = false;
        UpdateStatus = Txt.Get("Message.CheckingGithubReleases");
        try
        {
            var next = await GitHubUpdates.Shared.CheckAsync(System.Version.Parse(Version), token);
            if (next?.Digest != release?.Digest || next?.Version != release?.Version) package = null;
            release = next;
            UpdateAvailable = next != null;
            ReleaseNotes = next?.Notes ?? "";
            SettingsHint = next == null ? Txt.Get("UI.Settings") : Txt.Get("Message.SettingsVersion0Available", next.Version);
            UpdateStatus = next == null ? Txt.Get("Message.YouAreUpToDate") : Txt.Get("Message.Version0AvailableForWindowsX64", next.Version);
        }
        catch (Exception ex)
        {
            ShowUpdateError(ex is InvalidDataException ? ex.Message : Txt.Get("Message.UnableToCheckReleasesTryAgain"));
        }
        finally { UpdateBusy = false; }
    }

    /// <summary>Przechowuje zweryfikowaną paczkę do osobnej decyzji o uruchomieniu.</summary>
    [RelayCommand(CanExecute = nameof(CanDownload), IncludeCancelCommand = true)]
    private async Task DownloadUpdateAsync(CancellationToken token)
    {
        if (release == null) return;
        UpdateBusy = true;
        UpdateError = false;
        UpdateStatus = Txt.Get("Message.DownloadingVersion0AndCheckingPackage", release.Version);
        try
        {
            package = await GitHubUpdates.Shared.DownloadAsync(release, token);
            UpdateStatus = Txt.Get("Message.Version0VerifiedYouCanRun", release.Version);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { UpdateStatus = Txt.Get("Message.DownloadCancelled"); }
        catch (Exception ex) { ShowUpdateError(Txt.Get("Message.DownloadOrVerificationError") + ex.Message); }
        finally { UpdateBusy = false; }
    }

    /// <summary>Uruchamia osobną kopię. Podmiana instalacji wymaga potwierdzenia w nowym procesie.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private void StartUpdate()
    {
        if (release == null || package == null || OtherInstance()) return;
        if (dialogs.Show(new(Txt.Get("Message.RunVersion0", release.Version),
            Txt.Get("Message.TheCurrentWindowWillCloseAnd"),
            Txt.Get("Message.Run"))) != DialogChoice.Accept) return;
        try
        {
            string parent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Poligon", "GrafikaV2", "Pakiety");
            string exe = GitHubUpdates.Prepare(package, release.Version, parent);
            using var child = Process.Start(new ProcessStartInfo(exe)
            {
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                ArgumentList = { "--offer-install", Environment.ProcessId.ToString() }
            }) ?? throw new IOException(Txt.Get("Message.PackageDidNotStart"));
            Application.Current.Shutdown();
        }
        catch (Exception ex) { ShowUpdateError(Txt.Get("Message.UpdateDidNotStart") + ex.Message); }
    }

    /// <summary>Po zamknięciu poprzedniego procesu proponuje użycie istniejącego instalatora z kopią zapasową.</summary>
    internal async Task OfferInstallAsync(int parentId)
    {
        if (InstallationService.RunningFromTarget) return;
        try
        {
            using var parent = Process.GetProcessById(parentId);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await parent.WaitForExitAsync(timeout.Token);
        }
        catch (ArgumentException) { /* Poprzedni proces już się zakończył. */ }
        catch (Exception) { return; }
        if (Application.Current.Dispatcher.HasShutdownStarted) return;
        RefreshCommands();
        // Starsze aktualizatory rozpakowują tylko znane im biblioteki, pomijając m.in. obsługę PDF.
        if (!InstallationService.Complete(AppContext.BaseDirectory, Model.BrokerFile.GetProjectName))
        {
            if (dialogs.Show(new(Txt.Get("Message.Update"), Txt.Get("UI.CompleteCodecs"),
                Txt.Get("UI.DownloadAndVerify"))) != DialogChoice.Accept) return;
            try
            {
                UpdateBusy = true;
                var exact = await GitHubUpdates.Shared.CheckAsync(System.Version.Parse(Version), CancellationToken.None, exact: true)
                    ?? throw new InvalidDataException(Txt.Get("Message.UnknownVersionFormat"));
                UpdateStatus = Txt.Get("Message.DownloadingVersion0AndCheckingPackage", Version);
                var bytes = await GitHubUpdates.Shared.DownloadAsync(exact, CancellationToken.None);
                if (Application.Current.Dispatcher.HasShutdownStarted) return;
                string exe = GitHubUpdates.Prepare(bytes, exact.Version, Path.Combine(Path.GetDirectoryName(Model.PhotoLibrary.DefaultPath)!, "Pakiety"));
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!,
                    ArgumentList = { "--offer-install", Environment.ProcessId.ToString() } });
                Application.Current.Shutdown();
            }
            catch (Exception ex) { dialogs.Show(new(Txt.Get("Message.Update"), ex.Message, error: true)); }
            finally { UpdateBusy = false; }
            return;
        }
        if (canManage) Update();
        else if (canInstall && dialogs.Show(new(Txt.Get("Message.InstallInProfile"),
            Txt.Get("Message.Version0IsRunningFromA", Version, InstallPath), Txt.Get("Message.Install"))) == DialogChoice.Accept)
            Install();
    }
}
