using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Model;

// Jedna sesja galerii. Wszystkie zmiany kolekcji wykonuje wątek WPF.
internal sealed class ThumbnailCache(ImageSource placeholder)
{
    private const int Capacity = 200;
    private const long ByteLimit = 48L * 1024 * 1024;
    private readonly LinkedList<Photo> recent = new();
    private readonly Dictionary<Photo, LinkedListNode<Photo>> nodes = [];
    private readonly HashSet<Photo> visible = [];
    private long bytes;

    private static long Cost(Photo photo) => photo.Image is BitmapSource bitmap
        ? (long)bitmap.PixelWidth * bitmap.PixelHeight * Math.Max(4, (bitmap.Format.BitsPerPixel + 7) / 8)
        : 0;

    internal void Store(Photo photo, BitmapImage bitmap)
    {
        if (nodes.Remove(photo, out var old))
        {
            recent.Remove(old);
            bytes -= Cost(photo);
        }
        photo.Image = bitmap;
        bytes += Cost(photo);
        nodes.Add(photo, recent.AddLast(photo));
        Trim();
    }

    internal bool IsVisible(Photo photo) => visible.Contains(photo);

    internal void SetViewport(IEnumerable<Photo> items)
    {
        visible.Clear();
        foreach (var photo in items)
        {
            visible.Add(photo);
            if (nodes.TryGetValue(photo, out var node))
            {
                recent.Remove(node);
                recent.AddLast(node);
            }
            else if (photo.WasEvicted)
            {
                photo.WasEvicted = false;
                _ = photo.RestoreAsync();
            }
        }
        Trim();
    }

    private void Trim()
    {
        // Widoczny fragment ma pierwszeństwo, nawet przy nietypowo dużym oknie.
        var current = recent.First;
        while (current != null && (nodes.Count > Capacity || bytes > ByteLimit))
        {
            var candidate = current;
            current = current.Next;
            var photo = candidate.Value;
            if (visible.Contains(photo)) continue;
            recent.Remove(candidate);
            nodes.Remove(photo);
            bytes -= Cost(photo);
            photo.WasEvicted = true;
            photo.Image = placeholder;
        }
    }

    internal void Clear()
    {
        foreach (var photo in recent) photo.Image = placeholder;
        recent.Clear();
        visible.Clear();
        nodes.Clear();
        bytes = 0;
    }
}
