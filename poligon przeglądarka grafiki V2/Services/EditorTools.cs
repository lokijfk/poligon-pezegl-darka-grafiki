using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Narzędzia edytora. Operacje pikselowe korzystają z prostego kanału alfa BGRA.</summary>
internal static class EditorTools
{
    internal static BitmapSource Bgra(BitmapSource image) => image.Format == PixelFormats.Bgra32
        ? image : new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);

    /// <summary>Histogram podglądu RGB o 256 przedziałach. Pierwiastek uwidacznia mniej liczne kolory.</summary>
    internal static BitmapSource Histogram(BitmapSource source)
    {
        double scale = 512d / Math.Max(source.PixelWidth, source.PixelHeight);
        if (scale < 1) source = ImageEdits.Scale(source, Math.Max(1, (int)(source.PixelWidth * scale)),
            Math.Max(1, (int)(source.PixelHeight * scale)));
        byte[] pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
        Bgra(source).CopyPixels(pixels, source.PixelWidth * 4, 0);
        int[] counts = new int[768];
        for (int i = 0; i < pixels.Length; i += 4)
            if (pixels[i + 3] != 0)
                for (int c = 0; c < 3; c++) counts[pixels[i + c] * 3 + c]++;
        int max = Math.Max(1, counts.Max());
        var graph = new byte[256 * 3 * 72];
        Array.Fill(graph, (byte)27);
        for (int i = 0; i < counts.Length; i++)
            for (int y = 0; y < 72 * Math.Sqrt((double)counts[i] / max); y++)
                graph[(71 - y) * 768 + i] = 240;
        var result = BitmapSource.Create(256, 72, 96, 96, PixelFormats.Bgr24, null, graph, 768);
        result.Freeze();
        return result;
    }

    /// <summary>Filtr Gaussa 3×3, maska wyostrzająca albo mediana z sąsiedztwa. Zachowuje alfa.</summary>
    internal static BitmapSource Filter(BitmapSource source, string operation, int strength)
    {
        int w = source.PixelWidth, h = source.PixelHeight;
        if ((long)w * h > ImageEdits.MaxPixels) throw new ArgumentException(Txt.Get("Message.EnterDimensionsBetween1And32"));
        var input = new byte[w * h * 4];
        Bgra(source).CopyPixels(input, w * 4, 0);
        var output = new byte[input.Length];
        bool median = operation == "EdNoise", sharpen = operation == "EdSharpen";
        Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = 4 }, y =>
        {
            Span<byte> values = stackalloc byte[9];
            Span<int> offsets = stackalloc int[9];
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                output[i + 3] = input[i + 3];
                int n = 0;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int p = (Math.Clamp(y + dy, 0, h - 1) * w + Math.Clamp(x + dx, 0, w - 1)) * 4;
                    offsets[n++] = input[p + 3] == 0 ? i : p;
                }
                for (int c = 0; c < 3; c++)
                {
                    for (int k = 0; k < 9; k++) values[k] = input[offsets[k] + c];
                    int original = values[4];
                    int target;
                    if (median)
                    {
                        values.Sort();
                        target = values[4];
                    }
                    else
                    {
                        int smooth = (values[0] + values[2] + values[6] + values[8] +
                            2 * (values[1] + values[3] + values[5] + values[7]) + 4 * original + 8) / 16;
                        target = sharpen ? original + 2 * (original - smooth) : smooth;
                    }
                    output[i + c] = (byte)Math.Clamp(original + (target - original) * strength / 100, 0, 255);
                }
            }
        });
        var result = BitmapSource.Create(w, h, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, output, w * 4);
        result.Freeze();
        return result;
    }

    /// <summary>Rysuje w zaznaczonym obszarze, dopasowując tekst i logo bez zmiany ich proporcji.</summary>
    internal static BitmapSource Overlay(BitmapSource source, Int32Rect area, string kind, string text,
        Color color, int opacity, BitmapSource? logo)
    {
        int w = source.PixelWidth, h = source.PixelHeight;
        if ((long)w * h > ImageEdits.MaxPixels) throw new ArgumentException(Txt.Get("Message.EnterDimensionsBetween1And32"));
        var rect = new Rect(0, 0, area.Width, area.Height);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushClip(new RectangleGeometry(rect));
            context.PushOpacity(opacity / 100d);
            var brush = new SolidColorBrush(color);
            double stroke = Math.Max(1, Math.Min(rect.Width, rect.Height) / 30);
            var pen = new Pen(brush, stroke);
            switch (kind)
            {
                case "EdFrame":
                    rect.Inflate(-stroke / 2, -stroke / 2);
                    context.DrawRectangle(null, pen, rect);
                    break;
                case "EdEllipse":
                    context.DrawEllipse(null, pen, new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2),
                        (rect.Width - stroke) / 2, (rect.Height - stroke) / 2);
                    break;
                case "EdLogo" when logo != null:
                    double ratio = Math.Min(rect.Width / logo.PixelWidth, rect.Height / logo.PixelHeight);
                    var size = new Size(logo.PixelWidth * ratio, logo.PixelHeight * ratio);
                    context.DrawImage(logo, new Rect(rect.Right - size.Width, rect.Bottom - size.Height, size.Width, size.Height));
                    break;
                default:
                    var label = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        new Typeface("Segoe UI"), 80, brush, 1);
                    double scale = Math.Min(rect.Width / Math.Max(1, label.Width), rect.Height / label.Height);
                    context.PushTransform(new TranslateTransform(rect.Right - label.Width * scale, rect.Bottom - label.Height * scale));
                    context.PushTransform(new ScaleTransform(scale, scale));
                    context.DrawText(label, new Point());
                    context.Pop();
                    context.Pop();
                    break;
            }
            context.Pop();
            context.Pop();
        }
        var rendered = new RenderTargetBitmap(area.Width, area.Height, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(visual);
        // Zachowaj DPI i półprzezroczyste piksele poza rysunkiem.
        byte[] pixels = new byte[w * h * 4], row = new byte[area.Width * 4];
        Bgra(source).CopyPixels(pixels, w * 4, 0);
        for (int y = 0; y < area.Height; y++)
        {
            rendered.CopyPixels(new Int32Rect(0, y, area.Width, 1), row, row.Length, 0);
            int offset = ((y + area.Y) * w + area.X) * 4;
            for (int x = 0; x < row.Length; x += 4)
            {
                int alpha = row[x + 3];
                if (alpha == 0) continue;
                int i = offset + x;
                int background = pixels[i + 3] * (255 - alpha);
                int total = alpha * 255 + background;
                for (int c = 0; c < 3; c++)
                    pixels[i + c] = (byte)Math.Min(255, (row[x + c] * 65025 + pixels[i + c] * background + total / 2) / total);
                pixels[i + 3] = (byte)((total + 127) / 255);
            }
        }
        var result = BitmapSource.Create(w, h, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, w * 4);
        result.Freeze();
        return result;
    }
}
