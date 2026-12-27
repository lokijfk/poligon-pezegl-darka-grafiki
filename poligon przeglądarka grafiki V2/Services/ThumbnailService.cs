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
    /// <param name="token">Token anulowania bieżącej operacji.</param>
    /// <param name="stillRequired">Opcjonalny warunek sprawdzany po zakończeniu oczekiwania na dekoder.</param>
    /// <returns>Zamrożona bitmapa lub <see langword="null"/>, jeśli obraz nie jest już potrzebny.</returns>
    internal static async Task<BitmapImage?> DecodeAsync(string path, CancellationToken token, Func<bool>? stillRequired)
    {
        await DecodeSlots.WaitAsync(token);
        try
        {
            if (stillRequired != null && !stillRequired()) return null;
            return await Task.Run(() =>
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.Read | FileShare.Delete);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelHeight = 200;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }, token);
        }
        finally
        {
            DecodeSlots.Release();
        }
    }
}
