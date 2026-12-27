using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Pełnoekranowy podgląd zdjęcia z powiększaniem względem kursora.</summary>
public partial class ViewWindow : Window
{
    /// <summary>Czas bezczynności przed ukryciem przycisków i kursora.</summary>
    private readonly DispatcherTimer idle = new() { Interval = TimeSpan.FromSeconds(3) };
    /// <summary>Ostatni punkt przeciągania w układzie płótna.</summary>
    private Point? dragPoint;
    /// <summary>Odróżnia ruch wskaźnika od zdarzeń WPF po wyświetleniu okna pod nieruchomym kursorem.</summary>
    private Point? lastPointer;
    /// <summary>Położenie lewego górnego rogu obrazu.</summary>
    private Point origin;
    /// <summary>Tryb dopasowania automatycznie reaguje na zmianę ekranu.</summary>
    private bool fitted = true;
    /// <summary>Stosunek liczby pikseli na ekranie do liczby pikseli pliku.</summary>
    internal double Zoom { get; private set; } = 1;
    /// <summary>Model aktywnego podglądu.</summary>
    private ViewWindowViewModel Viewer => (ViewWindowViewModel)DataContext;
    /// <summary>Środek obszaru wyświetlania w jednostkach WPF.</summary>
    private Point Center => new(Surface.ActualWidth / 2, Surface.ActualHeight / 2);

    /// <summary>Przygotowuje okno i mechanizm ukrywania kontrolek.</summary>
    public ViewWindow()
    {
        InitializeComponent();
        idle.Tick += HideControls;
    }

    /// <summary>Po zamknięciu podglądu przewija listę do ostatnio oglądanego zdjęcia.</summary>
    internal static void Open(ListBox list, Photo photo, bool slideshow = false)
    {
        if (list.DataContext is not MainWindowViewModel owner) return;
        int index = owner.Photos.IndexOf(photo);
        if (index < 0) return;
        var model = new ViewWindowViewModel(owner, index);
        var window = new ViewWindow { Owner = GetWindow(list), DataContext = model, startSlides = slideshow };
        window.ShowDialog();
        if (model.Index < owner.Photos.Count && owner.Photos[model.Index].Path == model.CurrentPath)
        {
            list.SelectedItem = owner.Photos[model.Index];
            list.ScrollIntoView(list.SelectedItem);
        }
    }

    /// <summary>Żądanie pokazu przekazane z galerii, ważne do pierwszego odczytu.</summary>
    private bool startSlides;

    /// <summary>Wybiera ekran okna źródłowego i wczytuje pierwsze zdjęcie.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        MonitorButton.Visibility = FullscreenMonitor.Place(this, false) > 1 ? Visibility.Visible : Visibility.Collapsed;
        Viewer.PropertyChanged += ImageChanged;
        idle.Start();
        await Viewer.MoveAsync(0);
        if (startSlides && IsLoaded) Viewer.ToggleSlides();
    }

    /// <summary>Zapamiętuje położenie po rozmieszczeniu okna na docelowym monitorze.</summary>
    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        lastPointer = Mouse.GetPosition(this);
    }

    /// <summary>Przerywa oczekiwanie podglądu bez zatrzymywania galerii.</summary>
    protected override void OnClosed(EventArgs e)
    {
        idle.Stop();
        idle.Tick -= HideControls;
        Viewer.PropertyChanged -= ImageChanged;
        Viewer.Dispose();
        base.OnClosed(e);
    }

    /// <summary>Każde nowe zdjęcie zaczyna od dopasowania do monitora.</summary>
    private void ImageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewWindowViewModel.Image)) ResetZoom(true);
    }

    /// <summary>Przelicza rozmiar po zmianie dostępnej powierzchni.</summary>
    private void ViewportChanged(object sender, SizeChangedEventArgs e)
    {
        if (DataContext is ViewWindowViewModel && IsLoaded) ResetZoom(fitted, Zoom);
    }

    /// <summary>Wyznacza skalę mieszczącą cały obraz w granicach widoku.</summary>
    private double FitScale()
    {
        if (Viewer.Image is not { } image) return 1;
        var dpi = VisualTreeHelper.GetDpi(Surface);
        double fraction = BrokerIni.GetBroker().FullscreenFitPercent / 100.0;
        return fraction * Math.Min(Surface.ActualWidth * dpi.DpiScaleX / image.PixelWidth,
            Surface.ActualHeight * dpi.DpiScaleY / image.PixelHeight);
    }

    /// <summary>Wyśrodkowuje obraz przy dopasowaniu albo zadanej skali fizycznej.</summary>
    internal void ResetZoom(bool fit, double scale = 1)
    {
        if (Viewer.Image == null || Surface.ActualWidth <= 0 || Surface.ActualHeight <= 0) return;
        fitted = fit;
        ResizePicture(fit ? FitScale() : scale);
        Position(Center.X - Picture.Width / 2, Center.Y - Picture.Height / 2);
    }

    /// <summary>Przelicza piksele obrazu na jednostki WPF z uwzględnieniem DPI monitora.</summary>
    private void ResizePicture(double scale)
    {
        if (Viewer.Image is not { } image) return;
        var dpi = VisualTreeHelper.GetDpi(Surface);
        Zoom = scale;
        Picture.Width = image.PixelWidth * Zoom / dpi.DpiScaleX;
        Picture.Height = image.PixelHeight * Zoom / dpi.DpiScaleY;
        Percent.Text = $"{Zoom * 100:0.#}%";
    }

    /// <summary>Utrzymuje wybrany punkt obrazu pod kursorem, o ile pozwalają na to krawędzie.</summary>
    internal void ZoomAt(Point point, double factor)
    {
        if (Viewer.Image == null) return;
        double fit = FitScale();
        double scale = Math.Clamp(Zoom * factor, Math.Min(fit, 0.1), Math.Max(fit, 32));
        double ratio = scale / Zoom;
        fitted = false;
        ResizePicture(scale);
        Position(point.X - (point.X - origin.X) * ratio, point.Y - (point.Y - origin.Y) * ratio);
    }

    /// <summary>Ogranicza przesuwanie do brzegów zdjęcia i centruje krótszy wymiar.</summary>
    private void Position(double x, double y)
    {
        static double Clamp(double pos, double space) =>
            space >= 0 ? space / 2 : Math.Clamp(pos, space, 0);
        origin = new Point(Clamp(x, Surface.ActualWidth - Picture.Width),
            Clamp(y, Surface.ActualHeight - Picture.Height));
        if (Zoom == 1)
        {
            var dpi = VisualTreeHelper.GetDpi(Surface);
            origin = new Point(Math.Round(origin.X * dpi.DpiScaleX) / dpi.DpiScaleX,
                Math.Round(origin.Y * dpi.DpiScaleY) / dpi.DpiScaleY);
        }
        Canvas.SetLeft(Picture, origin.X);
        Canvas.SetTop(Picture, origin.Y);
    }

    /// <summary>Sumuje częściowe kroki rolki precyzyjnej do pełnego skoku.</summary>
    private int wheelRemainder;

    private async void Wheel(object sender, MouseWheelEventArgs e)
    {
        if (DetailsPanel.IsMouseOver) return;
        e.Handled = true;
        await HandleWheelAsync(e.Delta, Keyboard.Modifiers.HasFlag(ModifierKeys.Control), e.GetPosition(Surface));
    }

    /// <summary>Rolka w dół przechodzi do następnego zdjęcia. Ctrl zawsze skaluje względem kursora.</summary>
    internal async Task HandleWheelAsync(int delta, bool control, Point cursor)
    {
        if (control || !BrokerIni.GetBroker().WheelChangesPhoto)
        {
            wheelRemainder = 0;
            ZoomAt(cursor, Math.Pow(1.2, delta / 120.0));
            return;
        }
        if (Math.Sign(delta) != Math.Sign(wheelRemainder)) wheelRemainder = 0;
        wheelRemainder += delta;
        int steps = wheelRemainder / 120;
        wheelRemainder %= 120;
        if (steps != 0) await Viewer.MoveAsync(-steps);
    }

    /// <summary>Rozpoczyna przesuwanie lub przełącza dopasowanie i rozmiar rzeczywisty.</summary>
    private void StartDrag(object sender, MouseButtonEventArgs e)
    {
        if (Viewer.Image == null) return;
        if (e.ClickCount == 2) { ResetZoom(!fitted); return; }
        if (Surface.CaptureMouse()) dragPoint = e.GetPosition(Surface);
    }

    /// <summary>Przesuwa zdjęcie zgodnie z ruchem myszy.</summary>
    private void Drag(object sender, MouseEventArgs e)
    {
        if (dragPoint is not Point previous) return;
        var current = e.GetPosition(Surface);
        Position(origin.X + current.X - previous.X, origin.Y + current.Y - previous.Y);
        dragPoint = current;
    }

    /// <summary>Kończy przechwytywanie myszy.</summary>
    private void EndDrag(object sender, MouseButtonEventArgs e) => Surface.ReleaseMouseCapture();
    /// <summary>Usuwa punkt zaczepienia po utracie przechwycenia.</summary>
    private void ReleaseDrag(object sender, MouseEventArgs e) => dragPoint = null;

    /// <summary>Obsługuje nawigację, zmianę skali, wybór monitora i powrót do galerii.</summary>
    private async void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Escape or Key.I) &&
            Keyboard.FocusedElement is System.Windows.Controls.TextBox or System.Windows.Controls.ComboBox or System.Windows.Controls.ComboBoxItem)
            return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape: Close(); return;
            case Key.Space: case Key.F5:
                if (!e.IsRepeat) Viewer.ToggleSlides();
                return;
            case Key.Enter:
                if (Viewer.Standalone && Viewer.CurrentPath is string path)
                {
                    var main = new MainWindow { DataContext = new MainWindowViewModel(path) };
                    Application.Current.MainWindow = main;
                    main.Show();
                }
                Close();
                return;
            case Key.Left: await Viewer.MoveAsync(-1); return;
            case Key.Right: await Viewer.MoveAsync(1); return;
            case Key.Delete:
                if (!e.IsRepeat && !await Viewer.DeleteAsync() && IsLoaded) Close();
                return;
            case Key.D0: case Key.NumPad0: ResetZoom(true); break;
            case Key.D1: case Key.NumPad1: ResetZoom(false); break;
            case Key.Add: case Key.OemPlus: ZoomAt(Center, 1.2); break;
            case Key.Subtract: case Key.OemMinus: ZoomAt(Center, 1 / 1.2); break;
            case Key.I: if (!e.IsRepeat) ToggleDetails(this, e); break;
            case Key.M: if (!e.IsRepeat) MoveMonitor(); break;
            default: e.Handled = false; return;
        }
    }

    /// <summary>Przełącza ekran z zachowaniem trybu powiększenia.</summary>
    internal void MoveMonitor()
    {
        MonitorButton.Visibility = FullscreenMonitor.Place(this, true) > 1 ? Visibility.Visible : Visibility.Collapsed;
        ResetZoom(fitted, Zoom);
    }

    /// <summary>Ruch myszy przywraca kursor, ale tylko górna krawędź odsłania pasek.</summary>
    private void ShowControls(object sender, MouseEventArgs e)
    {
        Point position = e.GetPosition(this);
        if (!IsMouseOver || lastPointer == null || lastPointer == position) return;
        lastPointer = position;
        UpdateToolbar(position.Y);
        Cursor = dragPoint == null ? Cursors.Arrow : Cursors.Hand;
        idle.Stop();
        idle.Start();
    }

    /// <summary>Pozostawia pasek widoczny podczas przejścia od krawędzi do przycisków.</summary>
    internal void UpdateToolbar(double y)
    {
        if (dragPoint == null && y >= 0 && y <= 12)
            Toolbar.Visibility = Visibility.Visible;
        else if (y > Toolbar.Margin.Top + Toolbar.ActualHeight + 8)
            Toolbar.Visibility = Visibility.Hidden;
    }

    /// <summary>Ukrywa sterowanie, jeśli użytkownik nie przesuwa obrazu ani nie korzysta z paska.</summary>
    private void HideControls(object? sender, EventArgs e)
    {
        if (Toolbar.IsMouseOver || dragPoint != null) return;
        idle.Stop();
        Toolbar.Visibility = Visibility.Hidden;
        Cursor = Cursors.None;
    }

    /// <summary>Przechodzi do poprzedniego zdjęcia.</summary>
    private async void Previous(object sender, RoutedEventArgs e) => await Viewer.MoveAsync(-1);
    /// <summary>Przechodzi do następnego zdjęcia.</summary>
    private async void Next(object sender, RoutedEventArgs e) => await Viewer.MoveAsync(1);
    /// <summary>Powiększa względem środka widoku.</summary>
    private void ZoomIn(object sender, RoutedEventArgs e) => ZoomAt(Center, 1.2);
    /// <summary>Pomniejsza względem środka widoku.</summary>
    private void ZoomOut(object sender, RoutedEventArgs e) => ZoomAt(Center, 1 / 1.2);
    /// <summary>Wyświetla jeden piksel zdjęcia na piksel ekranu.</summary>
    private void ActualSize(object sender, RoutedEventArgs e) => ResetZoom(false);
    /// <summary>Dopasowuje obraz do dostępnego ekranu.</summary>
    private void Fit(object sender, RoutedEventArgs e) => ResetZoom(true);
    /// <summary>Przenosi okno na kolejny ekran.</summary>
    private void SwitchMonitor(object sender, RoutedEventArgs e) => MoveMonitor();
    /// <summary>Zamyka podgląd.</summary>
    private void Exit(object sender, RoutedEventArgs e) => Close();
    /// <summary>Przełącza panel informacji bez zmiany skali oglądanego zdjęcia.</summary>
    private void ToggleDetails(object sender, RoutedEventArgs e) =>
        DetailsPanel.Visibility = DetailsPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
}
