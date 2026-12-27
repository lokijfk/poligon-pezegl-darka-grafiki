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
    [ObservableProperty] private string settingsHint = "Ustawienia";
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
        UpdateStatus = "Sprawdzanie wydań na GitHubie…";
        try
        {
            var next = await GitHubUpdates.Shared.CheckAsync(System.Version.Parse(Version), token);
            if (next?.Digest != release?.Digest || next?.Version != release?.Version) package = null;
            release = next;
            UpdateAvailable = next != null;
            ReleaseNotes = next?.Notes ?? "";
            SettingsHint = next == null ? "Ustawienia" : $"Ustawienia · dostępna wersja {next.Version}";
            UpdateStatus = next == null ? "Używasz aktualnej wersji." : $"Dostępna wersja {next.Version} dla Windows x64.";
        }
        catch (Exception ex)
        {
            ShowUpdateError(ex is InvalidDataException ? ex.Message : "Nie udało się sprawdzić wydań. Spróbuj później.");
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
        UpdateStatus = $"Pobieranie wersji {release.Version} i sprawdzanie pakietu…";
        try
        {
            package = await GitHubUpdates.Shared.DownloadAsync(release, token);
            UpdateStatus = $"Zweryfikowano wersję {release.Version}. Możesz ją uruchomić do końca tej sesji.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { UpdateStatus = "Anulowano pobieranie."; }
        catch (Exception ex) { ShowUpdateError("Błąd pobierania lub weryfikacji. " + ex.Message); }
        finally { UpdateBusy = false; }
    }

    /// <summary>Uruchamia osobną kopię. Podmiana instalacji wymaga potwierdzenia w nowym procesie.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private void StartUpdate()
    {
        if (release == null || package == null || OtherInstance()) return;
        if (dialogs.Show(new($"Uruchomić wersję {release.Version}?",
            "Program zamknie bieżące okno i otworzy nową wersję z osobnego katalogu. Zapisz wcześniej zmiany. Instalację w profilu potwierdzisz osobno.",
            "Uruchom")) != DialogChoice.Accept) return;
        try
        {
            string parent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Poligon", "GrafikaV2", "Pakiety");
            string exe = GitHubUpdates.Prepare(package, release.Version, parent);
            using var child = Process.Start(new ProcessStartInfo(exe)
            {
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                ArgumentList = { "--offer-install", Environment.ProcessId.ToString() }
            }) ?? throw new IOException("Nie uruchomiono pakietu.");
            Application.Current.Shutdown();
        }
        catch (Exception ex) { ShowUpdateError("Nie uruchomiono aktualizacji. " + ex.Message); }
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
        if (canManage) Update();
        else if (canInstall && dialogs.Show(new("Zainstalować w profilu?",
            $"Wersja {Version} działa z osobnego katalogu. Zainstalować ją w {InstallPath}?", "Zainstaluj")) == DialogChoice.Accept)
            Install();
    }
}
