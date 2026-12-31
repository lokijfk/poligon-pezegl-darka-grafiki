using System.Windows;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Rysuje ramkę w przestrzeni podglądu bez zmiany rozmiaru kontrolek.</summary>
public sealed class CropOverlay : FrameworkElement
{
    private readonly Brush fill = new SolidColorBrush(Color.FromArgb(64, 61, 172, 255));
    private Rect bounds;

    internal void ShowFrame(Rect frame)
    {
        if (bounds == frame) return;
        bounds = frame;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (bounds.Width > 0 && bounds.Height > 0)
            dc.DrawRectangle(fill, new Pen(Brushes.White, ActualWidth / 600), bounds);
    }
}
