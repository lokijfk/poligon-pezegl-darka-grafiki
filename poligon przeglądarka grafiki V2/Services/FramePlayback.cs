using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Odtwarza klatki WebP i APNG na jednej powierzchni, zachowując skalę i położenie.</summary>
internal sealed class FramePlayback((BitmapSource Bitmap, int Delay)[] frames, int loops) : IDisposable
{
    internal const long MaxPixels = 24_000_000;
    private DispatcherTimer? timer;
    private WriteableBitmap? surface;
    private int index, cycles;

    internal BitmapSource Start()
    {
        surface = new WriteableBitmap(frames[0].Bitmap);
        timer = new DispatcherTimer(DispatcherPriority.Background);
        timer.Tick += Advance;
        Schedule();
        return surface;
    }

    private void Schedule()
    {
        timer!.Interval = TimeSpan.FromMilliseconds(Math.Clamp(frames[index].Delay, 10, 60000));
        timer.Start();
    }

    private void Advance(object? sender, EventArgs e)
    {
        timer!.Stop();
        if (++index == frames.Length)
        {
            if (++cycles == loops) return;
            index = 0;
        }
        surface!.Lock();
        try
        {
            frames[index].Bitmap.CopyPixels(System.Windows.Int32Rect.Empty, surface.BackBuffer,
                surface.BackBufferStride * surface.PixelHeight, surface.BackBufferStride);
            surface.AddDirtyRect(new(0, 0, surface.PixelWidth, surface.PixelHeight));
        }
        finally { surface.Unlock(); }
        Schedule();
    }

    public void Dispose()
    {
        if (timer == null) return;
        timer.Stop();
        timer.Tick -= Advance;
    }
}
