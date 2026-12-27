using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.Windows.Interop;
using MaterialDesignThemes.Wpf;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Okno przygotowania i wykonania operacji grupowych.</summary>
public partial class BatchWindow : Window
{
    /// <summary>Inicjuje widok podglądu zmian.</summary>
    public BatchWindow() => InitializeComponent();

    /// <summary>Ogranicza maksymalizację do obszaru roboczego bieżącego monitora.</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ((HwndSource)PresentationSource.FromVisual(this)).AddHook(MainWindow.HookProc);
    }

    /// <summary>Synchronizuje ikonę także po dwukrotnym kliknięciu belki.</summary>
    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (SizeIcon != null) SizeIcon.Kind = WindowState == WindowState.Maximized
            ? PackIconKind.WindowRestore : PackIconKind.WindowMaximize;
    }

    private void ToggleSize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseWindow(object sender, RoutedEventArgs e) => Close();

    /// <summary>Podczas pracy prosi o anulowanie i czeka na zakończenie zapisu.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (DataContext is not BatchViewModel { Busy: true } model) return;
        e.Cancel = true;
        model.CancelCommand.Execute(null);
    }
}
