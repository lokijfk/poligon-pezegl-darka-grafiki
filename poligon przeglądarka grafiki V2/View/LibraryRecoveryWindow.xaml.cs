using System.Windows;
using System.Windows.Interop;
using MaterialDesignThemes.Wpf;
using poligon_pezeglądarka_grafiki.ViewModel;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Okno przeglądu powiązań i zarządzania kopiami biblioteki.</summary>
public partial class LibraryRecoveryWindow : Window
{
    internal LibraryRecoveryWindow() => InitializeComponent();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ((HwndSource)PresentationSource.FromVisual(this)).AddHook(MainWindow.HookProc);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (SizeIcon != null) SizeIcon.Kind = WindowState == WindowState.Maximized
            ? PackIconKind.WindowRestore : PackIconKind.WindowMaximize;
    }

    private void ToggleSize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is LibraryRecoveryViewModel model) model.ScanCommand.Cancel();
        base.OnClosed(e);
    }
}
