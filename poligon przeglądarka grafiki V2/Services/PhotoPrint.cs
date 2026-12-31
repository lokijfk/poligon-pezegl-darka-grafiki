using poligon_pezeglądarka_grafiki.Model;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Wspólny układ podglądu, pliku PDF i wydruku. Wszystkie odległości są w milimetrach.</summary>
public sealed record PhotoPrint(Size Paper, Rect Bounds, BitmapSource Image)
{
    internal static PhotoPrint Fit(BitmapSource image, Size paper, double margin, double percent)
    {
        if (margin < 0 || 2 * margin >= Math.Min(paper.Width, paper.Height) || percent is <= 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(margin));
        double scale = Math.Min((paper.Width - 2 * margin) / image.PixelWidth,
                                (paper.Height - 2 * margin) / image.PixelHeight) * percent / 100;
        double w = image.PixelWidth * scale, h = image.PixelHeight * scale;
        return new(paper, new Rect((paper.Width - w) / 2, (paper.Height - h) / 2, w, h), image);
    }

    /// <summary>Zapisuje tylko widoczne piksele kadru. Nie dołącza oryginału, EXIF ani profilu GPS.</summary>
    internal void SavePdf(string path, bool overwrite = false, CancellationToken token = default)
    {
        if (!Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("PDF");
        SafeFiles.Write(path, stream => WritePdf(stream, token), overwrite, token);
    }

    // Strona PDF 1.4 z pojedynczym bezstratnym obrazem RGB i tablicą przesunięć obiektów.
    private void WritePdf(Stream stream, CancellationToken token)
    {
        const double pt = 72 / 25.4;
        long[] offsets = new long[7];
        void Put(string text) => stream.Write(Encoding.ASCII.GetBytes(text));
        void Begin(int number)
        {
            offsets[number] = stream.Position;
            Put($"{number} 0 obj\n");
        }
        Put("%PDF-1.4\n");
        Begin(1);
        Put("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        Begin(2);
        Put("<< /Type /Pages /Count 1 /Kids [3 0 R] >>\nendobj\n");
        Begin(3);
        Put(FormattableString.Invariant($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Paper.Width * pt:F5} {Paper.Height * pt:F5}] /Resources << /XObject << /Photo 5 0 R >> >> /Contents 4 0 R >>\nendobj\n"));
        Begin(4);
        var paint = FormattableString.Invariant($"q\n{Bounds.Width * pt:F5} 0 0 {Bounds.Height * pt:F5} {Bounds.X * pt:F5} {(Paper.Height - Bounds.Bottom) * pt:F5} cm\n/Photo Do\nQ\n");
        Put($"<< /Length {paint.Length} >>\nstream\n{paint}endstream\nendobj\n");
        Begin(5);
        Put($"<< /Type /XObject /Subtype /Image /Width {Image.PixelWidth} /Height {Image.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length 6 0 R >>\nstream\n");
        long start = stream.Position;
        using (var compressed = new ZLibStream(stream, CompressionLevel.Fastest, true))
            WritePixels(compressed, token);
        long length = stream.Position - start;
        Put("\nendstream\nendobj\n");
        Begin(6);
        Put($"{length}\nendobj\n");
        long xref = stream.Position;
        Put("xref\n0 7\n0000000000 65535 f \n");
        foreach (long offset in offsets.Skip(1)) Put($"{offset:D10} 00000 n \n");
        Put($"trailer\n<< /Size 7 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }

    /// <summary>Łączy przezroczystość z białym papierem, przetwarzając po jednym wierszu.</summary>
    private void WritePixels(Stream output, CancellationToken token)
    {
        var bitmap = EditorTools.Bgra(Image);
        int width = bitmap.PixelWidth;
        var source = new byte[checked(width * 4)];
        var rgb = new byte[checked(width * 3)];
        for (int y = 0; y < bitmap.PixelHeight; y++)
        {
            token.ThrowIfCancellationRequested();
            bitmap.CopyPixels(new Int32Rect(0, y, width, 1), source, source.Length, 0);
            for (int i = 0, j = 0; i < source.Length; i += 4)
            {
                int alpha = source[i + 3];
                for (int c = 2; c >= 0; c--)
                    rgb[j++] = (byte)(255 - ((255 - source[i + c]) * alpha + 127) / 255);
            }
            output.Write(rgb);
        }
    }
}
