using MaterialDesignThemes.Wpf;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Okno podglądu z listą wpisów, dopasowaniem i przewijaniem powiększonego obrazu.</summary>
public partial class DocumentWindow : Window
{
    private readonly DocumentViewModel model;
    private double zoom = 1;

    public DocumentWindow(string path)
    {
        InitializeComponent();
        DataContext = model = new DocumentViewModel(path);
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(model.Image) || model.Image == null) return;
            SetZoom(1);
            Viewport.ScrollToHome();
        };
        ContentRendered += Start;

        async void Start(object? sender, EventArgs e)
        {
            ContentRendered -= Start;
            await model.LoadAsync(path);
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ((HwndSource)PresentationSource.FromVisual(this)).AddHook(MainWindow.HookProc);
    }

    protected override async void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        await model.DisposeAsync();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (SizeIcon != null) SizeIcon.Kind = WindowState == WindowState.Maximized
            ? PackIconKind.WindowRestore : PackIconKind.WindowMaximize;
    }

    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void ToggleSize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Exit(object sender, RoutedEventArgs e) => Close();
    private void Fit(object sender, RoutedEventArgs e) => SetZoom(1);
    private void ZoomOut(object sender, RoutedEventArgs e) => SetZoom(zoom / 1.25);
    private void ZoomIn(object sender, RoutedEventArgs e) => SetZoom(zoom * 1.25);
    private void ResizePreview(object sender, SizeChangedEventArgs e) => SetZoom(zoom);

    private void SetZoom(double value)
    {
        if (model?.Image is not { } image) return;
        zoom = Math.Clamp(value, 0.25, 8);
        double scale = Math.Max(0, Math.Min((Viewport.ActualWidth - 22) / image.PixelWidth,
            (Viewport.ActualHeight - 22) / image.PixelHeight)) * zoom;
        Preview.Width = image.PixelWidth * scale;
        Preview.Height = image.PixelHeight * scale;
        ScaleLabel.Text = zoom.ToString("P0");
    }

    private void RevealSelection(object sender, SelectionChangedEventArgs e)
    {
        if (Contents.SelectedItem != null) Contents.ScrollIntoView(Contents.SelectedItem);
    }

    private void Wheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) SetZoom(zoom * (e.Delta > 0 ? 1.25 : 0.8));
        else if (Viewport.ScrollableHeight > 0) return;
        else if (e.Delta < 0) model.NextCommand.Execute(null);
        else model.PreviousCommand.Execute(null);
        e.Handled = true;
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.Right: case Key.PageDown: model.NextCommand.Execute(null); break;
            case Key.Left: case Key.PageUp: model.PreviousCommand.Execute(null); break;
            case Key.Home: if (model.Items.Length > 0) model.Index = 0; break;
            case Key.End: model.Index = model.Items.Length - 1; break;
            case Key.OemPlus: case Key.Add: SetZoom(zoom * 1.25); break;
            case Key.OemMinus: case Key.Subtract: SetZoom(zoom / 1.25); break;
            case Key.D0: case Key.NumPad0: SetZoom(1); break;
            default: return;
        }
        e.Handled = true;
    }
}
