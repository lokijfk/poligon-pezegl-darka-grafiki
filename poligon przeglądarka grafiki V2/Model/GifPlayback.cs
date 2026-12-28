using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>GDI+ składa częściowe klatki GIF, a WPF odświeża jedną powierzchnię bez zmiany zoomu.</summary>
internal sealed class GifPlayback(MemoryStream data, Bitmap source, int count) : IDisposable
{
    private DispatcherTimer? timer;
    private WriteableBitmap? surface;
    private int index;
    private int cycles;
    private readonly byte[] delays = source.PropertyIdList.Contains(0x5100)
        ? source.GetPropertyItem(0x5100)?.Value ?? [] : [];
    private readonly int repeats = source.PropertyIdList.Contains(0x5101) &&
        source.GetPropertyItem(0x5101)?.Value is { Length: >= 2 } loop ? BitConverter.ToUInt16(loop) : 1;

    /// <summary>Kopiuje skompresowany plik bez blokowania go na czas odtwarzania.</summary>
    internal static GifPlayback? Open(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 128 * 1024 * 1024) return null;
        var stream = new MemoryStream((int)file.Length);
        Bitmap? bitmap = null;
        bool transferred = false;
        try
        {
            file.CopyTo(stream);
            stream.Position = 0;
            bitmap = new Bitmap(stream);
            if (bitmap.RawFormat.Guid == ImageFormat.Gif.Guid && (long)bitmap.Width * bitmap.Height <= 16000000)
            {
                int frames = bitmap.GetFrameCount(FrameDimension.Time);
                if (frames > 1)
                {
                    var player = new GifPlayback(stream, bitmap, frames);
                    transferred = true;
                    return player;
                }
            }
        }
        catch (Exception ex) when (ex is ArgumentException or ExternalException or OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
        finally
        {
            if (!transferred)
            {
                bitmap?.Dispose();
                stream.Dispose();
            }
        }
        return null;
    }

    /// <summary>Tworzy powierzchnię dopiero po zaakceptowaniu wyniku przez okno podglądu.</summary>
    internal BitmapSource? Start()
    {
        surface = new WriteableBitmap(source.Width, source.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32, null);
        timer = new DispatcherTimer(DispatcherPriority.Background);
        timer.Tick += Advance;
        Advance(null, EventArgs.Empty);
        return timer.IsEnabled ? surface : null;
    }

    /// <summary>Wyświetla kolejną klatkę z opóźnieniem zapisanym w setnych częściach sekundy.</summary>
    private void Advance(object? sender, EventArgs args)
    {
        timer!.Stop();
        if (index == count)
        {
            if (++cycles == repeats) return;
            index = 0;
        }
        try
        {
            source.SelectActiveFrame(FrameDimension.Time, index);
            var area = new Rectangle(0, 0, source.Width, source.Height);
            var pixels = source.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                surface!.WritePixels(new Int32Rect(0, 0, area.Width, area.Height),
                    pixels.Scan0, checked(pixels.Stride * area.Height), pixels.Stride);
            }
            finally { source.UnlockBits(pixels); }
            int delay = delays.Length >= 4 * (index + 1) ? BitConverter.ToInt32(delays, index * 4) : 10;
            timer.Interval = TimeSpan.FromMilliseconds(delay < 2 ? 100 : Math.Min(delay, 65535) * 10);
            index++;
            timer.Start();
        }
        catch (Exception ex) when (ex is ArgumentException or ExternalException or InvalidOperationException or OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    /// <summary>Zatrzymuje zegar i zwalnia dekoder po zmianie zdjęcia lub zamknięciu okna.</summary>
    public void Dispose()
    {
        if (timer != null)
        {
            timer.Stop();
            timer.Tick -= Advance;
        }
        source.Dispose();
        data.Dispose();
    }
}
