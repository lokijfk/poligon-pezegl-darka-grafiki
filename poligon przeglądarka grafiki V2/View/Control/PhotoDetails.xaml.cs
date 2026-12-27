using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Controls;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Wspólny panel właściwości dla galerii i pełnego ekranu.</summary>
public partial class PhotoDetails : UserControl
{
    internal PhotoDetailsViewModel Model { get; } = new();

    /// <summary>Ścieżka powiązana z zaznaczeniem w widoku nadrzędnym.</summary>
    public static readonly DependencyProperty PhotoPathProperty = DependencyProperty.Register(
        nameof(PhotoPath), typeof(string), typeof(PhotoDetails),
        new PropertyMetadata(null, (obj, _) => ((PhotoDetails)obj).Refresh()));

    /// <summary>Plik, którego dane mają zostać wyświetlone.</summary>
    public string? PhotoPath
    {
        get => (string?)GetValue(PhotoPathProperty);
        set => SetValue(PhotoPathProperty, value);
    }

    /// <summary>Wstrzymuje odczyt po ukryciu panelu.</summary>
    public PhotoDetails()
    {
        InitializeComponent();
        ContentPanel.DataContext = Model;
        Loaded += (_, _) =>
        {
            if (Window.GetWindow(this) is not Window window) return;
            window.SizeChanged += WindowResized;
            host = window;
            LimitPreview();
        };
        Unloaded += (_, _) =>
        {
            if (host != null) host.SizeChanged -= WindowResized;
            host = null;
        };
        IsVisibleChanged += (_, _) => Refresh();
    }

    private Window? host;
    private void WindowResized(object sender, SizeChangedEventArgs e) => LimitPreview();

    /// <summary>Pozostawia miejsce na pasek wyboru pola i nagłówek zdjęcia.</summary>
    private void LimitPreview() => AiPreview.MaxHeight = Math.Max(100, (host?.ActualHeight ?? 600) * 0.52);

    private void ResizePreview(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e) =>
        AiPreview.Height = Math.Clamp(AiPreview.ActualHeight - e.VerticalChange, 100, AiPreview.MaxHeight);

    private void TogglePreviewSize(object sender, RoutedEventArgs e) =>
        AiPreview.Height = AiPreview.Height > 160 ? 160 : AiPreview.MaxHeight;

    private void Refresh() => _ = Model.SelectAsync(IsVisible ? PhotoPath : null);
}
