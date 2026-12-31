using System.IO;
using System.Runtime.InteropServices;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Połączenie z systemowym SQLite Windows używane wyłącznie przez pamięć miniatur.</summary>
internal sealed class ThumbnailDatabase : IDisposable
{
    private const string Library = "winsqlite3.dll";
    private const CallingConvention Convention = CallingConvention.Cdecl;
    private IntPtr db;

    [DllImport(Library, CallingConvention = Convention, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int sqlite3_open16(string path, out IntPtr db);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern int sqlite3_close(IntPtr db);
    [DllImport(Library, CallingConvention = Convention, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int size, out IntPtr statement, IntPtr tail);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern int sqlite3_finalize(IntPtr statement);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern int sqlite3_step(IntPtr statement);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern long sqlite3_column_int64(IntPtr statement, int i);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern IntPtr sqlite3_column_text16(IntPtr statement, int i);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern IntPtr sqlite3_column_blob(IntPtr statement, int i);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern int sqlite3_column_bytes(IntPtr statement, int i);
    [DllImport(Library, CallingConvention = Convention)]
    private static extern int sqlite3_bind_blob(IntPtr statement, int i, byte[] bytes, int size, IntPtr destructor);
    [DllImport(Library, CallingConvention = Convention, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int sqlite3_bind_text16(IntPtr statement, int i, string text, int size, IntPtr destructor);

    internal sealed class Failure(int code) : IOException($"SQLite ({code})")
    {
        internal int Code => code;
    }

    private static void Check(int code)
    {
        if (code != 0) throw new Failure(code);
    }

    internal ThumbnailDatabase(string path)
    {
        try
        {
            Check(sqlite3_open16(path, out db));
            Execute("PRAGMA busy_timeout=100");
            Execute("PRAGMA auto_vacuum=FULL");
            Execute("PRAGMA journal_mode=MEMORY");
            Execute("PRAGMA synchronous=OFF");
            Execute("CREATE TABLE IF NOT EXISTS thumbs(path TEXT, rotate INTEGER, stamp INTEGER, size INTEGER, used INTEGER, exif INTEGER, pixels BLOB, PRIMARY KEY(path,rotate))");
            Execute("CREATE INDEX IF NOT EXISTS recent ON thumbs(used)");
        }
        catch { Dispose(); throw; }
    }

    /// <summary>Ścieżki i dane obrazu zawsze są wiązane jako parametry.</summary>
    internal sealed class Query : IDisposable
    {
        private IntPtr handle;
        internal Query(IntPtr db, string sql, string? path, byte[]? pixels)
        {
            try
            {
                Check(sqlite3_prepare16_v2(db, sql, -1, out handle, IntPtr.Zero));
                if (path != null) Check(sqlite3_bind_text16(handle, 1, path, -1, new IntPtr(-1)));
                if (pixels != null) Check(sqlite3_bind_blob(handle, 2, pixels, pixels.Length, new IntPtr(-1)));
            }
            catch { Dispose(); throw; }
        }

        internal bool Next() => sqlite3_step(handle) switch
        {
            100 => true,
            101 => false,
            int code => throw new Failure(code)
        };

        internal long Number(int i) => sqlite3_column_int64(handle, i);
        internal string Text(int i) => Marshal.PtrToStringUni(sqlite3_column_text16(handle, i)) ?? "";
        internal byte[] Bytes(int i)
        {
            int length = sqlite3_column_bytes(handle, i);
            if (length is <= 0 or > 4194304) throw new InvalidDataException();
            var bytes = new byte[length];
            var source = sqlite3_column_blob(handle, i);
            if (source == IntPtr.Zero) throw new InvalidDataException();
            Marshal.Copy(source, bytes, 0, length);
            return bytes;
        }

        public void Dispose()
        {
            sqlite3_finalize(handle);
            handle = IntPtr.Zero;
        }
    }

    internal Query Read(string sql, string? path = null) => new(db, sql, path, null);
    internal long Execute(string sql, string? path = null, byte[]? pixels = null)
    {
        using var query = new Query(db, sql, path, pixels);
        return query.Next() ? query.Number(0) : 0;
    }

    public void Dispose()
    {
        if (db != IntPtr.Zero) sqlite3_close(db);
        db = IntPtr.Zero;
    }
}
