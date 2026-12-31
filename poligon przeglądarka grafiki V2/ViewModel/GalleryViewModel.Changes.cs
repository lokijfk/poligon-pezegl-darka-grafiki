using System.IO;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class GalleryViewModel
{
    private Photo CreatePhoto(FileInfo file, bool autoRotate, CancellationToken token) => new(file.FullName)
    {
        Rating = Library?.RatingFor(file.FullName) ?? 0,
        LibraryBadge = Library?.Badge(file.FullName) ?? "",
        DuplicateGroup = results?.Groups.GetValueOrDefault(file.FullName) ?? 0,
        SimilarityBadge = results?.SimilarityBadge(file.FullName) ?? "",
        AutoRotateExif = autoRotate,
        Size = file.Length, DateModified = file.LastWriteTime,
        Icon = icon, Image = iconsOnly ? FormatImage(file.Extension) : placeholder.Value, Ctoken = token, Cache = Thumbnails
    };

    /// <summary>Przygotowuje tylko brakujące i zmienione obrazy. Stara galeria działa do końca odczytu.</summary>
    internal async Task<bool> SynchronizeAsync(GalleryRequest request, HashSet<string> modified, Func<bool> ready,
        Func<HashSet<string>> pinned, Func<Action> capture, Action<int> updateCount)
    {
        if (cts == null) return true;
        var token = cts.Token;
        if (ThumbnailService.Disk is { Enabled: true } disk && modified.Count > 0)
            await Task.Run(() =>
            {
                foreach (string path in modified)
                {
                    token.ThrowIfCancellationRequested();
                    disk.Invalidate(path);
                }
            }, token);
        var files = await BrokerFile.ReadGalleryAsync(request.Folder, request.Sort, request.Direction, request.Filter, token);
        files = await SortDetailsAsync(files, request, token);
        token.ThrowIfCancellationRequested();
        if (!ready()) return false;
        int previous = Photos.Count;
        var old = new Dictionary<string, Photo>(StringComparer.Ordinal);
        foreach (var item in Photos) old.TryAdd(item.Path, item);
        int limit = Lock == Marker.End ? previous + PageSize : Math.Max(PageSize, previous);
        int count = request.Paged && !request.Icons ? Math.Min(files.Length, limit) : files.Length;
        if (count < files.Length)
        {
            var keep = pinned();
            count = Math.Max(count, Array.FindLastIndex(files, f => keep.Contains(f.FullName)) + 1);
        }
        var target = new Photo[count];
        var added = new List<Photo>();
        bool rotate = BrokerIni.GetBroker().AutoRotateExif;
        for (int i = 0; i < count; i++)
        {
            var file = files[i];
            if (!modified.Contains(file.FullName) && old.TryGetValue(file.FullName, out var photo) && photo.Size == file.Length &&
                photo.DateModified == file.LastWriteTime)
            {
                target[i] = photo;
                continue;
            }
            target[i] = CreatePhoto(file, rotate, token);
            added.Add(target[i]);
        }
        if (!request.Icons) foreach (var group in added.Chunk(ThumbnailService.Parallelism))
        {
            await Task.WhenAll(group.Select(p => p.LoadAfterWriteAsync(token)));
            token.ThrowIfCancellationRequested();
            if (!ready() || Photos.Count != previous) return false;
        }

        // Zaktualizuj również niewczytaną część kolejki, nawet jeśli widoczne pliki są bez zmian.
        galleryFiles = files;
        nextFile = requestedEnd = count;
        FilesToLoad = files.Length;
        FileLoaded = count;
        updateCount(files.Length);
        if (!Photos.SequenceEqual(target))
        {
            var restore = capture();
            Lock = Marker.Lock;
            try
            {
                var retained = target.ToHashSet();
                for (int i = Photos.Count - 1; i >= 0; i--)
                    if (!retained.Contains(Photos[i]))
                    {
                        Thumbnails?.Forget(Photos[i]);
                        Photos.RemoveAt(i);
                    }
                for (int i = 0; i < count; i++)
                {
                    if (i < Photos.Count && Photos[i] == target[i]) continue;
                    int from = old.GetValueOrDefault(target[i].Path) == target[i] ? Photos.IndexOf(target[i]) : -1;
                    if (from < 0) Photos.Insert(i, target[i]);
                    else Photos.Move(from, i);
                }
                restore();
            }
            finally { Lock = count < files.Length ? Marker.Unlock : Marker.End; }
        }
        else Lock = count < files.Length ? Marker.Unlock : Marker.End;
        return true;
    }
}
