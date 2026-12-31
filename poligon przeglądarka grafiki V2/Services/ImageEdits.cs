using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Przekształcenia pikseli niezależne od rozmiaru kontrolki podglądu.</summary>
internal static class ImageEdits
{
    /// <summary>Ogranicza pamięć niezbędną do przeskalowania obrazu.</summary>
    internal const long MaxPixels = 64_000_000;

    /// <summary>Przelicza zaznaczenie w obu kierunkach na prostokąt wewnątrz bitmapy.</summary>
    internal static Int32Rect Selection(Point start, Point end, Size view, BitmapSource image)
    {
        if (view.Width <= 0 || view.Height <= 0) return Int32Rect.Empty;
        int X(double x) => (int)Math.Round(Math.Clamp(x / view.Width, 0, 1) * image.PixelWidth);
        int Y(double y) => (int)Math.Round(Math.Clamp(y / view.Height, 0, 1) * image.PixelHeight);
        int x1 = X(start.X), x2 = X(end.X), y1 = Y(start.Y), y2 = Y(end.Y);
        return new Int32Rect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));
    }

    /// <summary>Skaluje niezależnie w obu osiach do docelowych wymiarów w pikselach.</summary>
    internal static BitmapSource Scale(BitmapSource source, int width, int height)
    {
        if (width <= 0 || height <= 0 || width > 32768 || height > 32768 || (long)width * height > MaxPixels)
            throw new ArgumentException(Txt.Get("Message.EnterDimensionsBetween1And32"));
        return new TransformedBitmap(source, new ScaleTransform(
            (double)width / source.PixelWidth, (double)height / source.PixelHeight));
    }

    /// <summary>Obraca lub odbija obraz zgodnie z orientacją zapisaną przez aparat.</summary>
    internal static BitmapSource Orient(BitmapSource source, int orientation)
    {
        Transform? transform = orientation switch
        {
            2 => new ScaleTransform(-1, 1),
            3 => new RotateTransform(180),
            4 => new ScaleTransform(1, -1),
            5 => new MatrixTransform(0, 1, 1, 0, 0, 0),
            6 => new RotateTransform(90),
            7 => new MatrixTransform(0, -1, -1, 0, 0, 0),
            8 => new RotateTransform(-90),
            _ => null
        };
        return transform == null ? source : new TransformedBitmap(source, transform);
    }

    /// <summary>Koryguje kanały koloru względem środka skali i pozostawia kanał alfa bez zmian.</summary>
    internal static BitmapSource Adjust(BitmapSource source, int brightness, int contrast,
        int saturation = 0, int red = 0, int green = 0, int blue = 0)
    {
        if ((brightness | contrast | saturation | red | green | blue) == 0) return source;
        var pixels = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = checked(pixels.PixelWidth * 4);
        byte[] data = new byte[checked(stride * pixels.PixelHeight)];
        pixels.CopyPixels(data, stride, 0);
        var lut = new byte[256];
        double gain = (100 + contrast) / 100.0;
        for (int i = 0; i < lut.Length; i++)
            lut[i] = (byte)Math.Clamp(Math.Round((i - 127.5) * gain + 127.5 + brightness * 2.55), 0, 255);
        for (int i = 0; i < data.Length; i += 4)
        {
            int b = lut[data[i]], g = lut[data[i + 1]], r = lut[data[i + 2]];
            int y = (54 * r + 183 * g + 19 * b + 128) >> 8;
            data[i] = (byte)Math.Clamp(b + blue + (b - y) * saturation / 100, 0, 255);
            data[i + 1] = (byte)Math.Clamp(g + green + (g - y) * saturation / 100, 0, 255);
            data[i + 2] = (byte)Math.Clamp(r + red + (r - y) * saturation / 100, 0, 255);
        }
        var result = BitmapSource.Create(pixels.PixelWidth, pixels.PixelHeight, source.DpiX, source.DpiY,
            PixelFormats.Bgra32, null, data, stride);
        result.Freeze();
        return result;
    }

    /// <summary>Nadaje zdjęciu klasyczny odcień sepii bez zmiany kanału alfa.</summary>
    internal static BitmapSource Sepia(BitmapSource source)
    {
        var pixels = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = checked(pixels.PixelWidth * 4);
        byte[] data = new byte[checked(stride * pixels.PixelHeight)];
        pixels.CopyPixels(data, stride, 0);
        static byte Channel(int sum) => (byte)Math.Min(255, (sum + 500) / 1000);
        for (int i = 0; i < data.Length; i += 4)
        {
            int b = data[i], g = data[i + 1], r = data[i + 2];
            data[i] = Channel(272 * r + 534 * g + 131 * b);
            data[i + 1] = Channel(349 * r + 686 * g + 168 * b);
            data[i + 2] = Channel(393 * r + 769 * g + 189 * b);
        }
        return BitmapSource.Create(pixels.PixelWidth, pixels.PixelHeight, source.DpiX, source.DpiY,
            PixelFormats.Bgra32, null, data, stride);
    }

    /// <summary>Zachowuje przezroczystość przy konwersji do odcieni szarości.</summary>
    internal static BitmapSource Grayscale(BitmapSource source)
    {
        if (source.Format == PixelFormats.Bgr24 || source.Format == PixelFormats.Bgr32 ||
            source.Format == PixelFormats.Rgb24 || source.Format == PixelFormats.Gray32Float)
            return new FormatConvertedBitmap(source, PixelFormats.Gray32Float, null, 0);
        var pixels = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = checked(pixels.PixelWidth * 4);
        byte[] data = new byte[checked(stride * pixels.PixelHeight)];
        pixels.CopyPixels(data, stride, 0);
        bool opaque = true;
        for (int i = 0; i < data.Length; i += 4)
        {
            opaque &= data[i + 3] == 255;
            byte gray = (byte)((data[i] * 114 + data[i + 1] * 587 + data[i + 2] * 299 + 500) / 1000);
            data[i] = data[i + 1] = data[i + 2] = gray;
        }
        return opaque ? new FormatConvertedBitmap(source, PixelFormats.Gray32Float, null, 0)
            : BitmapSource.Create(pixels.PixelWidth, pixels.PixelHeight, source.DpiX, source.DpiY,
                PixelFormats.Bgra32, null, data, stride);
    }
}
