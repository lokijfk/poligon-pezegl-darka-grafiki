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
        string message = "Program zostanie zamknięty. Niezapisane zmiany mogą zostać utracone.\n\n" +
            (file == null ? "Nie udało się zapisać dziennika." : $"Dziennik błędu:\n{file}");
        try { new DialogService().Show(new("Nieoczekiwany błąd programu", message, error: true)); }
        catch (Exception ex) { Log.Write(LogLevel.Critical, ex.ToString()); }
        finally { Shutdown(1); }
    }

    /// <summary>Wybiera okno startowe zależnie od argumentów wywołania.</summary>
    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        bool standalone = e.Args.Length > 0 && File.Exists(e.Args[0]);
        if (standalone) WindowViewModel.ApplyTheme(BrokerIni.GetBroker().SwitchToggleButton);
        Window window = standalone
            ? new ViewWindow { DataContext = new ViewWindowViewModel(e.Args[0]) }
            : new MainWindow { DataContext = new MainWindowViewModel() };
        window.Show();
        if (window.DataContext is not MainWindowViewModel vm) return;
        var preferences = vm.Preferences;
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
