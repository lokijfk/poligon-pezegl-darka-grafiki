using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Model;


/// <summary>Przechowuje miniatury jednej sesji galerii. Kolekcje są aktualizowane w wątku WPF.</summary>
/// <param name="placeholder">Obraz wyświetlany po zwolnieniu miniatury.</param>
internal sealed class ThumbnailCache(ImageSource placeholder)
{
    /// <summary>Docelowy limit liczby miniatur.</summary>
    internal const int Capacity = 128;
    /// <summary>Docelowy limit pamięci w bajtach.</summary>
    private const long ByteLimit = 28L * 1024 * 1024;
    /// <summary>Zdjęcia uporządkowane od najdawniej używanych.</summary>
    private readonly LinkedList<Photo> recent = new();
    /// <summary>Indeks węzłów umożliwiający zmianę kolejności bez przeszukiwania listy.</summary>
    private readonly Dictionary<Photo, LinkedListNode<Photo>> nodes = [];
    /// <summary>Zdjęcia w widocznym obszarze i jego buforze, chronione przed usunięciem z pamięci.</summary>
    private readonly HashSet<Photo> visible = [];
    /// <summary>Szacowany koszt przechowywanych bitmap w bajtach.</summary>
    private long bytes;

    /// <summary>Szacuje koszt zdekodowanej bitmapy na podstawie liczby pikseli i formatu.</summary>
    private static long Cost(Photo photo) => photo.Image is BitmapSource bitmap
        ? (long)bitmap.PixelWidth * bitmap.PixelHeight * Math.Max(4, (bitmap.Format.BitsPerPixel + 7) / 8)
        : 0;

    /// <summary>Podmienia miniaturę, aktualizuje koszt i egzekwuje limity.</summary>
    internal void Store(Photo photo, BitmapSource bitmap)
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

    internal void Forget(Photo photo)
    {
        visible.Remove(photo);
        if (!nodes.Remove(photo, out var node)) return;
        bytes -= Cost(photo);
        recent.Remove(node);
    }

    /// <summary>Sprawdza, czy zdjęcie jest w bieżącym obszarze widoku.</summary>
    internal bool IsVisible(Photo photo) => visible.Contains(photo);

    /// <summary>Aktualizuje zbiór widocznych zdjęć i zleca odtworzenie brakujących miniatur.</summary>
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

    /// <summary>Zwalnia najdawniej używane niewidoczne miniatury. Widoczne mają pierwszeństwo przed limitami.</summary>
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

    /// <summary>Zastępuje bitmapy grafiką tymczasową i zeruje stan pamięci podręcznej.</summary>
    internal void Clear()
    {
        foreach (var photo in recent) photo.Image = placeholder;
        recent.Clear();
        visible.Clear();
        nodes.Clear();
        bytes = 0;
    }
}
