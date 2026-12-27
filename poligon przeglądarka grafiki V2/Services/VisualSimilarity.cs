using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Wzorzec wyszukiwania i minimalna ocena podobieństwa w procentach.</summary>
internal sealed record VisualQuery(string Path, int Minimum);

/// <summary>Porównuje układ jasności i kolorów na małej, stałej siatce bez zapisywania obrazów.</summary>
internal static class VisualSimilarity
{
    private const int Side = 24;
    private const int Count = Side * Side;

    /// <summary>Dekoduje tylko widok do porównania. Przezroczystość nakłada na neutralną szarość.</summary>
    private static byte[] Read(string path, bool autoRotate)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        int orientation = autoRotate ? ExifBlock.Preview(stream, out _)?.Orientation ?? 1 : 1;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = bitmap.DecodePixelHeight = Side;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        var pixels = new FormatConvertedBitmap(ImageEdits.Orient(bitmap, orientation), PixelFormats.Pbgra32, null, 0);
        byte[] data = new byte[Count * 4];
        pixels.CopyPixels(data, Side * 4, 0);
        for (int i = 0; i < data.Length; i += 4)
        {
            int gray = (255 - data[i + 3]) / 2;
            for (int c = 0; c < 3; c++) data[i + c] += (byte)gray;
            data[i + 3] = (byte)((29 * data[i] + 150 * data[i + 1] + 77 * data[i + 2]) >> 8);
        }
        return data;
    }

    /// <summary>Łączy zgodność kontrastu z odległością kolorów. Stała stabilizuje obrazy o małym kontraście.</summary>
    private static int Score(byte[] a, byte[] b)
    {
        double sumA = 0, sumB = 0, squares = 0, products = 0, colorError = 0;
        for (int i = 0; i < a.Length; i += 4)
        {
            int x = a[i + 3], y = b[i + 3];
            sumA += x;
            sumB += y;
            squares += x * x + y * y;
            products += x * y;
            for (int c = 0; c < 3; c++)
            {
                int diff = a[i + c] - b[i + c];
                colorError += diff * diff;
            }
        }
        double variance = squares - (sumA * sumA + sumB * sumB) / Count;
        double covariance = products - sumA * sumB / Count;
        const double smooth = Count * 64;
        double structure = Math.Clamp((2 * covariance + smooth) / (variance + smooth), 0, 1);
        double color = Math.Max(0, 1 - Math.Sqrt(colorError / (3 * Count)) / 160);
        return (int)Math.Round(100 * structure * color);
    }

    /// <summary>Wzorzec, jeśli spełnia filtry, trafia przed wyniki. Remisy zachowują kolejność galerii.</summary>
    internal static SearchResult Rank(FileInfo[] files, VisualQuery query, bool autoRotate, int skipped,
        CancellationToken token, IProgress<(int Done, int Total)>? progress)
    {
        token.ThrowIfCancellationRequested();
        byte[] reference;
        try { reference = Read(query.Path, autoRotate); }
        catch (Exception ex) when (Unreadable(ex))
        {
            throw new InvalidDataException("Nie można odczytać zdjęcia wzorcowego. Wybierz inne zdjęcie.", ex);
        }
        var scores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var hits = new List<FileInfo>();
        FileInfo? original = null;
        for (int i = 0; i < files.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var file = files[i];
            if (string.Equals(file.FullName, query.Path, StringComparison.OrdinalIgnoreCase)) original = file;
            else
            {
                try
                {
                    int score = Score(reference, Read(file.FullName, autoRotate));
                    if (score >= query.Minimum)
                    {
                        scores[file.FullName] = score;
                        hits.Add(file);
                    }
                }
                catch (Exception ex) when (Unreadable(ex)) { skipped++; }
            }
            if (i % 10 == 0 || i + 1 == files.Length) progress?.Report((i + 1, files.Length));
        }
        token.ThrowIfCancellationRequested();
        var ordered = hits.OrderByDescending(f => scores[f.FullName]);
        return new((original == null ? ordered.AsEnumerable() : ordered.Prepend(original)).ToArray(),
            new(), skipped, scores, original?.FullName);
    }

    private static bool Unreadable(Exception ex) => ex is IOException or UnauthorizedAccessException or
        NotSupportedException or ArgumentException or FormatException or InvalidOperationException or
        System.Runtime.InteropServices.COMException;
}
