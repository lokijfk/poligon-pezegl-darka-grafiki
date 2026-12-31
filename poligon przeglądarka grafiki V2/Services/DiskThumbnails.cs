using System.IO;
using System.Buffers;
using System.Numerics;
using System.IO.Compression;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Ustawienia zmieniane razem, aby zadania galerii widziały spójny limit i zasady czyszczenia.</summary>
internal sealed record CachePolicy(bool Enabled, int LimitMiB, int Days, bool Evict, bool Missing);

/// <summary>Trwałe miniatury. Baza nie jest częścią biblioteki i nie zawiera oryginałów.</summary>
internal sealed class DiskThumbnails(string folder) : IDisposable
{
    internal string Folder => folder;
    private readonly string file = Path.Combine(folder, "thumbs-v1.sqlite");
    private readonly object gate = new();
    private ThumbnailDatabase? connection;
    private volatile CachePolicy policy = new(false, 2048, 90, true, true);
    private int generation;
    private bool closed;
    private long hits;
    internal long Hits => Interlocked.Read(ref hits);
    internal bool Enabled => policy.Enabled;
    internal int Generation => Volatile.Read(ref generation);

    internal readonly record struct Key(string Path, bool Rotate, long Stamp, long Size, int Generation)
    {
        internal int Variant => Rotate ? 1 : 0;
    }

    private ThumbnailDatabase Db => connection ??= Open();
    private ThumbnailDatabase Open()
    {
        Directory.CreateDirectory(Folder);
        return new ThumbnailDatabase(file);
    }

    /// <summary>Awaria dysku lub bazy nie może przerwać ładowania oryginału.</summary>
    private bool Access(Action<ThumbnailDatabase> action)
    {
        lock (gate)
        {
            if (closed) return false;
            try { action(Db); return true; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                or DllNotFoundException or EntryPointNotFoundException or NotSupportedException)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                if (ex is ThumbnailDatabase.Failure { Code: 11 or 26 })
                {
                    connection?.Dispose();
                    connection = null;
                    try { File.Delete(file); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                }
                return false;
            }
        }
    }

    internal Task ConfigureAsync(CachePolicy value)
    {
        policy = value;
        int revision = Interlocked.Increment(ref generation);
        if (!value.Enabled) return Task.CompletedTask;
        return Task.Run(() =>
        {
            var files = new List<(string Path, long Used)>();
            Access(db =>
            {
                if (revision != Generation) return;
                Expire(db);
                Trim(db, 0);
                if (!value.Missing) return;
                using var query = db.Read("SELECT path,used FROM thumbs");
                while (query.Next()) files.Add((query.Text(0), query.Number(1)));
            });
            // Nie trzymaj blokady SQLite podczas sprawdzania dostępności nośnika.
            foreach (var item in files)
            {
                if (revision != Generation) break;
                try
                {
                    if (!Path.IsPathFullyQualified(item.Path) || item.Path.StartsWith(@"\\", StringComparison.Ordinal)) continue;
                    File.GetAttributes(item.Path);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    if (Directory.Exists(Path.GetPathRoot(item.Path)))
                        Access(db => db.Execute($"DELETE FROM thumbs WHERE path=? AND used={item.Used}", item.Path));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
            }
        });
    }

    private void Expire(ThumbnailDatabase db) =>
        db.Execute($"DELETE FROM thumbs WHERE used < {DateTime.UtcNow.AddDays(-policy.Days).Ticks}");

    /// <summary>Limit obejmuje również indeksy SQLite. Przy braku miejsca zwalnia partię najstarszych wpisów.</summary>
    private bool Trim(ThumbnailDatabase db, long reserve)
    {
        long limit = policy.LimitMiB * 1048576L;
        long page = db.Execute("PRAGMA page_size");
        if (reserve >= limit) return false;
        while (db.Execute("PRAGMA page_count") * page + reserve > limit)
        {
            if (!policy.Evict && reserve > 0) return false;
            db.Execute("DELETE FROM thumbs WHERE rowid IN (SELECT rowid FROM thumbs ORDER BY used LIMIT 32)");
            if (db.Execute("SELECT changes()") == 0) return false;
        }
        return true;
    }

    /// <summary>Edytor może zachować rozmiar i czas zapisu. Usuń obie wersje obrotu z bazy.</summary>
    internal void Invalidate(string path)
    {
        if (Enabled) Access(db => db.Execute("DELETE FROM thumbs WHERE path=?", path));
    }

    /// <summary>Odczyt nie wymaga ponownego analizowania EXIF ani dekodowania pełnego zdjęcia.</summary>
    internal (BitmapSource Image, bool HasExif)? Find(Key key)
    {
        using var data = new ThumbnailBuffer();
        bool exif = false;
        if (!Enabled || !Access(db =>
        {
            if (Generation != key.Generation) return;
            long row, used;
            using (var query = db.Read($"SELECT rowid,used,exif,pixels FROM thumbs WHERE path=? AND rotate={key.Variant} AND stamp={key.Stamp} AND size={key.Size}", key.Path))
            {
                if (!query.Next()) return;
                row = query.Number(0);
                used = query.Number(1);
                if (used < DateTime.UtcNow.AddDays(-policy.Days).Ticks) return;
                exif = query.Number(2) != 0;
                query.ReadBytes(3, data);
            }
            if (used < DateTime.UtcNow.AddMinutes(-1).Ticks)
                db.Execute($"UPDATE thumbs SET used={DateTime.UtcNow.Ticks} WHERE rowid={row} AND used={used}");
        }) || data.Length == 0) return null;
        try
        {
            using var input = new MemoryStream(data.Data, 0, data.Length, writable: false);
            using var reader = new BinaryReader(input);
            int w = reader.ReadInt32(), h = reader.ReadInt32();
            double dx = reader.ReadDouble(), dy = reader.ReadDouble();
            if (w <= 0 || h <= 0 || (long)w * h > 1000000 || !(dx is > 0 and <= 100000 && dy is > 0 and <= 100000)) return null;
            int length = w * h * 4;
            using var buffer = MemoryPool<byte>.Shared.Rent(length);
            var pixels = buffer.Memory.Span[..length];
            using var compressed = new ZLibStream(input, CompressionMode.Decompress);
            compressed.ReadExactly(pixels);
            if (compressed.ReadByte() != -1) return null;
            Predict(pixels, w * 4, true);
            System.Runtime.InteropServices.MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer.Memory, out var array);
            var image = BitmapSource.Create(w, h, dx, dy, PixelFormats.Bgra32, null, array.Array!, w * 4);
            image.Freeze();
            Interlocked.Increment(ref hits);
            return (image, exif);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException) { return null; }
    }

    /// <summary>Różnice między wierszami zmniejszają rozmiar danych bez utraty kolorów.</summary>
    private static void Predict(Span<byte> pixels, int stride, bool restore)
    {
        int step = Vector<byte>.Count;
        if (stride < step) step = pixels.Length + 1;
        if (restore)
        {
            int i = stride;
            for (; i <= pixels.Length - step; i += step)
                (new Vector<byte>(pixels[i..]) + new Vector<byte>(pixels[(i - stride)..])).CopyTo(pixels[i..]);
            for (; i < pixels.Length; i++) pixels[i] += pixels[i - stride];
        }
        else
        {
            int i = pixels.Length;
            while (i >= stride + step)
            {
                i -= step;
                (new Vector<byte>(pixels[i..]) - new Vector<byte>(pixels[(i - stride)..])).CopyTo(pixels[i..]);
            }
            while (--i >= stride) pixels[i] -= pixels[i - stride];
        }
    }

    /// <summary>Zachowuje kanał alfa i DPI. Kompresja odbywa się poza blokadą połączenia.</summary>
    internal void Save(Key key, BitmapSource image, bool exif)
    {
        int w = image.PixelWidth, h = image.PixelHeight;
        if (!Enabled || key.Generation != Generation || (long)w * h > 1000000) return;
        try
        {
            int length = w * h * 4;
            using var buffer = MemoryPool<byte>.Shared.Rent(length);
            System.Runtime.InteropServices.MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer.Memory, out var array);
            new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(array.Array!, w * 4, array.Offset);
            var pixels = buffer.Memory.Span[..length];
            Predict(pixels, w * 4, false);
            using var bytes = new ThumbnailBuffer();
            using var output = bytes.Start(length);
            using var writer = new BinaryWriter(output);
            writer.Write(w);
            writer.Write(h);
            writer.Write(image.DpiX);
            writer.Write(image.DpiY);
            using (var compressed = new ZLibStream(output, CompressionLevel.Fastest, true)) compressed.Write(pixels);
            bytes.Finish(output);
            Access(db =>
            {
                if (Generation != key.Generation || !Trim(db, bytes.Length + 32768)) return;
                db.Execute($"INSERT OR REPLACE INTO thumbs VALUES(?,{key.Variant},{key.Stamp},{key.Size},{DateTime.UtcNow.Ticks},{(exif ? 1 : 0)},?)", key.Path, bytes);
            });
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException or InvalidOperationException
            or System.Runtime.InteropServices.COMException) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    internal (long Count, long Bytes)? Stats(bool clear = false)
    {
        long count = 0, bytes = 0;
        if (clear) Interlocked.Increment(ref generation);
        if (!File.Exists(file) && !Enabled) return (0, 0);
        return Access(db =>
        {
            if (clear) db.Execute("DELETE FROM thumbs");
            count = db.Execute("SELECT count(*) FROM thumbs");
            bytes = new FileInfo(file).Length;
        }) ? (count, bytes) : null;
    }

    public void Dispose()
    {
        lock (gate)
        {
            closed = true;
            Interlocked.Increment(ref generation);
            connection?.Dispose();
            connection = null;
        }
    }
}
