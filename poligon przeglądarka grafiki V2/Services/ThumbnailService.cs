using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Ogranicza liczbę równocześnie dekodowanych miniatur.</summary>
internal static class ThumbnailService
{
    /// <summary>Maksymalna liczba równoległych operacji dekodowania.</summary>
    internal const int Parallelism = 4;
    /// <summary>Semafor współdzielony przez nowe i odtwarzane miniatury.</summary>
    private static readonly SemaphoreSlim DecodeSlots = new(Parallelism);

    /// <summary>Po uzyskaniu miejsca sprawdza aktualność żądania i dekoduje obraz poza wątkiem interfejsu.</summary>
    /// <param name="path">Ścieżka pliku obrazu.</param>
    /// <param name="autoRotate">Czy zastosować orientację z aparatu.</param>
    /// <param name="token">Token anulowania bieżącej operacji.</param>
    /// <param name="stillRequired">Opcjonalny warunek sprawdzany po zakończeniu oczekiwania na dekoder.</param>
    /// <returns>Zamrożona bitmapa lub <see langword="null"/>, jeśli obraz nie jest już potrzebny.</returns>
    internal static async Task<(BitmapSource Image, bool HasExif)?> DecodeAsync(string path, bool autoRotate, CancellationToken token, Func<bool>? stillRequired)
    {
        await DecodeSlots.WaitAsync(token);
        try
        {
            if (stillRequired != null && !stillRequired()) return null;
            return await Task.Run(() =>
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.Read | FileShare.Delete);
                var exif = Model.ExifBlock.Preview(stream, out _);
                int orientation = autoRotate ? exif?.Orientation ?? 1 : 1;
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                if (orientation is >= 5 and <= 8) bitmap.DecodePixelWidth = 200;
                else bitmap.DecodePixelHeight = 200;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                var image = ImageEdits.Orient(bitmap, orientation);
                image.Freeze();
                return (image, exif != null);
            }, token);
        }
        finally
        {
            DecodeSlots.Release();
        }
    }
}
