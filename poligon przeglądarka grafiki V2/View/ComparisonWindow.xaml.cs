using MaterialDesignThemes.Wpf;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Porównanie dwóch zdjęć bez zapisu zmian i bez przełączania zaznaczenia w galerii.</summary>
public partial class ComparisonWindow : Window
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly bool orient;
    internal ComparisonPhoto First { get; }
    internal ComparisonPhoto Second { get; }
    private ComparisonPhoto active;
    private Point? previous;

    internal ComparisonWindow(string left, string right, bool autoRotate)
    {
        orient = autoRotate;
        active = First = new(left);
        Second = new(right);
        InitializeComponent();
        FirstPane.Content = First;
        SecondPane.Content = Second;
    }

    /// <summary>Kolejny odczyt rozpoczyna dopiero po zakończeniu poprzedniego, ograniczając szczytowe zużycie pamięci.</summary>
    private async void LoadPhotos(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadPhotos;
        var token = lifetime.Token;
        await First.LoadAsync(orient, token);
        if (!token.IsCancellationRequested) await Second.LoadAsync(orient, token);
    }

    protected override void OnClosed(EventArgs e)
    {
        lifetime.Cancel();
        lifetime.Dispose();
        First.Image = Second.Image = null;
        base.OnClosed(e);
    }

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

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        First.ChangeDpi(newDpi);
        Second.ChangeDpi(newDpi);
    }

    private void ViewportChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Canvas { DataContext: ComparisonPhoto photo } canvas)
            photo.Resize(e.NewSize, VisualTreeHelper.GetDpi(canvas));
    }

    /// <summary>Przenosi skalę i względne położenie z ostatnio używanego panelu.</summary>
    private void LinkViews(object sender, RoutedEventArgs e) => SetBoth(active.Position);

    private void SetBoth(ComparisonPosition position)
    {
        First.Apply(position);
        Second.Apply(position);
    }

    internal void UpdateView(ComparisonPhoto photo, ComparisonPosition position)
    {
        active = photo;
        if (Linked.IsChecked == true) SetBoth(position);
        else photo.Apply(position);
    }

    private void Wheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not Canvas { DataContext: ComparisonPhoto { Image: not null } photo } canvas) return;
        UpdateView(photo, photo.ZoomAt(e.GetPosition(canvas), Math.Pow(1.2, e.Delta / 120.0)));
        e.Handled = true;
    }

    private void StartDrag(object sender, MouseButtonEventArgs e)
    {
        if (sender is Canvas { DataContext: ComparisonPhoto { Image: not null } } canvas && canvas.CaptureMouse())
            previous = e.GetPosition(canvas);
    }

    private void Drag(object sender, MouseEventArgs e)
    {
        if (sender is not Canvas { IsMouseCaptured: true, DataContext: ComparisonPhoto photo } canvas ||
            previous is not Point origin) return;
        var point = e.GetPosition(canvas);
        UpdateView(photo, photo.Pan(point - origin));
        previous = point;
    }

    private void EndDrag(object sender, MouseButtonEventArgs e) => ((Canvas)sender).ReleaseMouseCapture();
    private void ReleaseDrag(object sender, MouseEventArgs e) => previous = null;
    private void Fit(object sender, RoutedEventArgs e) => SetBoth(ComparisonPosition.Fit);
    private void Actual(object sender, RoutedEventArgs e) => SetBoth(ComparisonPosition.Actual);

    /// <summary>Zamienia gotowe panele bez ponownego dekodowania zdjęć.</summary>
    private void Swap(object sender, RoutedEventArgs e)
    {
        int first = Grid.GetColumn(FirstPane);
        Grid.SetColumn(FirstPane, 2 - first);
        Grid.SetColumn(SecondPane, first);
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.D0: case Key.NumPad0: Fit(this, e); break;
            case Key.D1: case Key.NumPad1: Actual(this, e); break;
            case Key.X: if (!e.IsRepeat) Swap(this, e); break;
            default: return;
        }
        e.Handled = true;
    }
}
