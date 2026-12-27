using CommunityToolkit.Mvvm.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Położenie środka widoku w ułamkach rozmiaru zdjęcia. Skala względem dopasowania albo pikseli.</summary>
internal readonly record struct ComparisonPosition(double X, double Y, double Scale, bool PixelScale)
{
    internal static ComparisonPosition Fit => new(0.5, 0.5, 1, false);
    internal static ComparisonPosition Actual => new(0.5, 0.5, 1, true);
}

/// <summary>Jedno zdjęcie porównania, niezależne od pamięci podręcznej miniatur.</summary>
public sealed partial class ComparisonPhoto(string path) : ObservableObject
{
    public string FilePath { get; } = path;
    public string Name => Path.GetFileName(FilePath);
    [ObservableProperty] private BitmapSource? image;
    [ObservableProperty] private string status = Txt.Get("UI.Loading");
    [ObservableProperty] private string details = "";
    [ObservableProperty] private double width;
    [ObservableProperty] private double height;
    [ObservableProperty] private double left;
    [ObservableProperty] private double top;

    private Size viewport;
    private DpiScale dpi = new(1, 1);
    internal ComparisonPosition Position { get; private set; } = ComparisonPosition.Fit;

    /// <summary>Dekoduje poza wątkiem okna. Błąd jednego pliku nie blokuje drugiego panelu.</summary>
    internal async Task LoadAsync(bool orient, CancellationToken token)
    {
        try
        {
            var decoded = await Task.Run(() => ViewWindowViewModel.Decode(FilePath, orient), token);
            if (token.IsCancellationRequested) return;
            Image = decoded;
            Status = "";
            Apply(Position);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or
            ArgumentException or FormatException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            if (!token.IsCancellationRequested) Status = Txt.Get("Message.CannotReadThisPhoto");
        }
    }

    /// <summary>Po zmianie monitora lub rozmiaru okna zachowuje skalę i wybrany fragment.</summary>
    internal void Resize(Size size, DpiScale scale)
    {
        viewport = size;
        dpi = scale;
        Apply(Position);
    }

    /// <summary>Zmiana DPI nie zawsze zmienia logiczne wymiary panelu.</summary>
    internal void ChangeDpi(DpiScale scale) => Resize(viewport, scale);

    /// <summary>Przelicza wspólną pozycję na piksele danego obrazu, ograniczając przesunięcie do krawędzi.</summary>
    internal void Apply(ComparisonPosition position)
    {
        Position = position;
        if (Image == null || viewport.Width <= 0 || viewport.Height <= 0) return;
        double w = Image.PixelWidth / dpi.DpiScaleX;
        double h = Image.PixelHeight / dpi.DpiScaleY;
        double zoom = position.Scale * (position.PixelScale ? 1 : Math.Min(viewport.Width / w, viewport.Height / h));
        Width = w * zoom;
        Height = h * zoom;
        Left = Offset(viewport.Width, Width, position.X);
        Top = Offset(viewport.Height, Height, position.Y);
        // W skali 1:1 wyrównanie do siatki monitora zapobiega rozmyciu krawędzi.
        if (zoom == 1)
        {
            Left = Math.Round(Left * dpi.DpiScaleX) / dpi.DpiScaleX;
            Top = Math.Round(Top * dpi.DpiScaleY) / dpi.DpiScaleY;
        }
        Details = $"{Image.PixelWidth} × {Image.PixelHeight} px   ·   {zoom:P1}";

        static double Offset(double available, double length, double center) => length <= available
            ? (available - length) / 2 : Math.Clamp(available / 2 - length * center, available - length, 0);
    }

    /// <summary>Powiększa względem kursora bez zmiany położenia wskazanego szczegółu.</summary>
    internal ComparisonPosition ZoomAt(Point point, double factor)
    {
        if (Width <= 0 || Height <= 0) return Position;
        double scale = Math.Clamp(Position.Scale * factor, Position.PixelScale ? 0.01 : 1, 64);
        if (scale == Position.Scale) return Position;
        if (!Position.PixelScale && scale == 1) return ComparisonPosition.Fit;
        double ratio = scale / Position.Scale;
        return new((point.X - Left + (viewport.Width / 2 - point.X) / ratio) / Width,
            (point.Y - Top + (viewport.Height / 2 - point.Y) / ratio) / Height, scale, Position.PixelScale);
    }

    /// <summary>Przelicza ruch myszy na przesunięcie proporcjonalne do wymiarów zdjęcia.</summary>
    internal ComparisonPosition Pan(Vector delta) => Position with
    {
        X = Width > viewport.Width ? Math.Clamp((viewport.Width / 2 - Left - delta.X) / Width, 0, 1) : 0.5,
        Y = Height > viewport.Height ? Math.Clamp((viewport.Height / 2 - Top - delta.Y) / Height, 0, 1) : 0.5
    };
}
