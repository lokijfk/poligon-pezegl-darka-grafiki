using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

internal static class ThumbnailService
{
    internal const int Parallelism = 4;
    private static readonly SemaphoreSlim DecodeSlots = new(Parallelism);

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
