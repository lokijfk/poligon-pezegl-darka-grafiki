using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Lokalna mapa przeglądowa Natural Earth w odwzorowaniu walcowym równoodległościowym.</summary>
public sealed class WorldMap : FrameworkElement
{
    private static readonly Geometry Land = Shape("World");
    private static readonly Geometry Borders = Shape("Borders");
    private static Geometry Shape(string name)
    {
        using var stream = typeof(WorldMap).Assembly.GetManifestResourceStream("Poligon." + name + ".path")!;
        using var reader = new StreamReader(stream);
        var geometry = Geometry.Parse(reader.ReadToEnd());
        geometry.Freeze();
        return geometry;
    }

    public static readonly DependencyProperty LocationProperty = DependencyProperty.Register(nameof(Location), typeof(object),
        typeof(WorldMap), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public object? Location { get => GetValue(LocationProperty); set => SetValue(LocationProperty, value); }
    public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(nameof(Zoom), typeof(double),
        typeof(WorldMap), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Zoom { get => (double)GetValue(ZoomProperty); set => SetValue(ZoomProperty, value); }

    private Matrix Projection()
    {
        var p = Location as GeoPoint ?? new GeoPoint(0, 0);
        double scale = Math.Min(ActualWidth / 360, ActualHeight / 180) * Math.Pow(2, Zoom);
        static double Offset(double w, double length, double point) =>
            length <= w ? (w - length) / 2 : Math.Clamp(w / 2 - point, w - length, 0);
        return new Matrix(scale, 0, 0, scale, Offset(ActualWidth, 360 * scale, (180 + p.Lon) * scale),
            Offset(ActualHeight, 180 * scale, (90 - p.Lat) * scale));
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var matrix = Projection();
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(20, 45, 70)), null, new Rect(RenderSize));
        dc.PushTransform(new MatrixTransform(matrix));
        dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(130, 185, 164)), null, Land);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromRgb(59, 104, 104)), .85 / matrix.M11), Borders);
        dc.Pop();
        if (Location is GeoPoint p)
        {
            var center = matrix.Transform(new Point(180 + p.Lon, 90 - p.Lat));
            dc.DrawEllipse(Brushes.OrangeRed, new Pen(Brushes.White, 2), center, 6, 6);
            dc.DrawEllipse(null, new Pen(Brushes.White, 1), center, 11, 11);
        }
        dc.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!IsEnabled || DataContext is not ExifEditorViewModel vm) return;
        var matrix = Projection();
        if (!matrix.HasInverse) return;
        matrix.Invert();
        var point = matrix.Transform(e.GetPosition(this));
        if (point.X is >= 0 and <= 360 && point.Y is >= 0 and <= 180)
            vm.Pick(new(90 - point.Y, point.X - 180));
    }
}
