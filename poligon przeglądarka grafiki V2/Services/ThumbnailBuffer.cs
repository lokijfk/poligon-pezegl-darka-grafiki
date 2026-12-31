using System.Buffers;
using System.IO;
using System.Runtime.InteropServices;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Bufor pojedynczego zadania. Do SQLite przekazujemy tylko zapisaną część tablicy.</summary>
internal sealed class ThumbnailBuffer : IDisposable
{
    private byte[]? rented;
    internal byte[] Data => rented ?? throw new InvalidOperationException();
    internal int Length { get; private set; }

    internal void Read(IntPtr source, int length)
    {
        rented = ArrayPool<byte>.Shared.Rent(length);
        Marshal.Copy(source, rented, 0, length);
        Length = length;
    }

    /// <summary>Rezerwa na nagłówek i narzut zlib dla danych niepoddających się kompresji.</summary>
    internal MemoryStream Start(int rawLength)
    {
        rented = ArrayPool<byte>.Shared.Rent(rawLength + rawLength / 100 + 256);
        var stream = new MemoryStream(rented, writable: true);
        stream.SetLength(0);
        return stream;
    }

    internal void Finish(MemoryStream output) => Length = checked((int)output.Length);

    public void Dispose()
    {
        if (rented != null) ArrayPool<byte>.Shared.Return(rented);
        rented = null;
    }
}
