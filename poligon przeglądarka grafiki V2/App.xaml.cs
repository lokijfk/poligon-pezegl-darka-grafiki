using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.View;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace poligon_pezeglądarka_grafiki;

/// <summary>Punkt startowy i obsługa nieoczekiwanych błędów aplikacji.</summary>
public partial class App : Application
{
    /// <summary>Plik biblioteki niezależny od plików instalacji i resetu INI.</summary>
    internal string LibraryPath { get; set; } = PhotoLibrary.DefaultPath;

    /// <summary>Katalog programu dla przenośnego INI, niezależny od katalogu roboczego procesu.</summary>
    internal string SettingsDirectory { get; init; } = AppContext.BaseDirectory;

    /// <summary>Numer wersji określony w projekcie aplikacji.</summary>
    public readonly string Version = InstallationService.Version;

    private bool stopping;

    /// <summary>Rejestruje obsługę błędów przed otwarciem pierwszego okna.</summary>
    public App()
    {
        DispatcherUnhandledException += OnDispatcherError;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Write(LogLevel.Critical, $"Błąd procesu {Version}: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Write(LogLevel.Error, $"Zadanie w tle {Version}: {e.Exception}");
            e.SetObserved();
        };
    }

    /// <summary>Po błędzie interfejsu nie kontynuuje pracy na potencjalnie niespójnym stanie.</summary>
    private void OnDispatcherError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (stopping) { Shutdown(1); return; }
        stopping = true;
        string? file = Log.TryWrite(LogLevel.Critical, $"Błąd interfejsu {Version}: {e.Exception}");
        string message = Txt.Get("Message.TheAppWillCloseUnsavedChanges") +
            (file == null ? Txt.Get("Message.CouldNotSaveTheLog") : Txt.Get("Message.ErrorLogN0", file));
        try { new DialogService().Show(new(Txt.Get("Message.UnexpectedApplicationError"), message, error: true)); }
        catch (Exception ex) { Log.Write(LogLevel.Critical, ex.ToString()); }
        finally { Shutdown(1); }
    }

    /// <summary>Wybiera okno startowe zależnie od argumentów wywołania.</summary>
    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        try
        {
            string code = BrokerIni.GetBroker().LanguageCode;
            if (string.IsNullOrWhiteSpace(code)) code = System.Globalization.CultureInfo.CurrentUICulture.Name;
            Txt.Current.Reload(Txt.OfficialFolder, Txt.UserFolder, code);
        }
        catch (InvalidDataException ex)
        {
            // Stary aktualizator nie rozpakowywał folderu Languages. Słownik dialogów jest wtedy niedostępny.
            MessageBox.Show($"Extract the complete ZIP before starting Poligon.\n\n{ex.Message}",
                "Poligon · Languages", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        bool standalone = e.Args.Length > 0 && File.Exists(e.Args[0]);
        if (!standalone)
        {
            var disk = new DiskThumbnails(Path.Combine(Path.GetDirectoryName(LibraryPath)!, "ThumbnailCache"));
            ThumbnailService.Disk = disk;
            _ = disk.ConfigureAsync(BrokerIni.GetBroker().ThumbnailPolicy);
            Exit += (_, _) => ThumbnailService.Disk?.Dispose();
        }
        if (standalone) WindowViewModel.ApplyTheme(BrokerIni.GetBroker().SwitchToggleButton);
        Window window = standalone
            ? DocumentSource.Supports(e.Args[0])
                ? new DocumentWindow(Path.GetFullPath(e.Args[0]))
                : new ViewWindow { DataContext = new ViewWindowViewModel(e.Args[0]) }
            : new MainWindow { DataContext = new MainWindowViewModel() };
        window.Show();
        if (window.DataContext is not MainWindowViewModel vm) return;
        var preferences = vm.Preferences;
        if (e.Args is ["--associations"])
        {
            preferences.OpenAssociations = true;
            if (vm.SelectedView != "Settings") vm.SelectionChangedCommand.Execute("Settings");
            else if (vm.SelectedViewModel is View.Control.Settings panel) panel.ShowAssociations();
        }
        else if (e.Args.Length == 0) preferences.OfferProfile();
        window.Closed += (_, _) =>
        {
            preferences.CheckUpdatesCommand.Cancel();
            preferences.DownloadUpdateCommand.Cancel();
        };
        if (e.Args is ["--offer-install", var pid] && int.TryParse(pid, out int parentId))
            await preferences.OfferInstallAsync(parentId);
        else if (preferences.CheckOnStartup)
            await preferences.CheckUpdatesCommand.ExecuteAsync(null);
    }
}
