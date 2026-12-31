using System.IO;
using System.Buffers.Binary;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Składa prostokąty APNG. Dane pikseli każdej klatki rozpakowuje systemowy dekoder PNG.</summary>
internal static class PngAnimation
{
    private static int Int(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadInt32BigEndian(b);
    private static int Short(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadUInt16BigEndian(b);

    internal static bool HasFrames(Stream stream)
    {
        long pos = stream.Position;
        try
        {
            stream.Position = 8;
            Span<byte> header = stackalloc byte[8];
            while (stream.Position + 12 <= stream.Length)
            {
                stream.ReadExactly(header);
                int length = Int(header);
                if (length < 0 || stream.Position + length + 4 > stream.Length) return false;
                if (header[4..].SequenceEqual("acTL"u8)) return length == 8;
                if (header[4..].SequenceEqual("IDAT"u8)) return false;
                stream.Position += length + 4L;
            }
            return false;
        }
        finally { stream.Position = pos; }
    }

    internal static FramePlayback? Open(Stream input)
    {
        if (input.Length > 64 * 1024 * 1024 || !HasFrames(input)) return null;
        input.Position = 0;
        byte[] file = new byte[input.Length];
        input.ReadExactly(file);
        int width = Int(file.AsSpan(16)), height = Int(file.AsSpan(20));
        if (width is <= 0 or > 32768 || height is <= 0 or > 32768) return null;
        var frames = new List<(BitmapSource, int)>();
        byte[]? canvas = null, control = null;
        int count = 0, loops = 0;
        using var common = new MemoryStream();
        using var parts = new MemoryStream();
        for (int p = 8; p <= file.Length - 12;)
        {
            int length = Int(file.AsSpan(p));
            if (length < 0 || length > file.Length - p - 12) return null;
            var kind = file.AsSpan(p + 4, 4);
            var data = file.AsSpan(p + 8, length);
            if (kind.SequenceEqual("acTL"u8))
            {
                if (canvas != null || length != 8) return null;
                count = Int(data);
                loops = Int(data[4..]);
                if (count is < 2 or > 256 || loops < 0 || (long)width * height * count > FramePlayback.MaxPixels) return null;
                canvas = new byte[width * height * 4];
            }
            else if (kind.SequenceEqual("PLTE"u8) || kind.SequenceEqual("tRNS"u8))
            {
                if (common.Length + length > 2048) return null;
                common.Write(file, p, length + 12);
            }
            else if (kind.SequenceEqual("fcTL"u8) || kind.SequenceEqual("IEND"u8))
            {
                if (canvas == null) return null;
                if (control != null)
                {
                    if (frames.Count >= count || parts.Length == 0) return null;
                    var c = control.AsSpan();
                    int w = Int(c[4..]), h = Int(c[8..]), x = Int(c[12..]), y = Int(c[16..]);
                    if (w <= 0 || h <= 0 || x < 0 || y < 0 || x > width - w || y > height - h || c[24] > 2 || c[25] > 1)
                        return null;
                    using var png = new MemoryStream();
                    png.Write(file, 0, 8);
                    byte[] ihdr = file[16..29];
                    c[4..12].CopyTo(ihdr);
                    Chunk(png, "IHDR"u8, ihdr);
                    common.WriteTo(png);
                    parts.WriteTo(png);
                    Chunk(png, "IEND"u8, []);
                    png.Position = 0;
                    var bitmap = BitmapFrame.Create(png, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0);
                    byte[] rect = new byte[w * h * 4];
                    converted.CopyPixels(rect, w * 4, 0);
                    byte[]? previous = c[24] == 2 ? (byte[])canvas.Clone() : null;
                    for (int row = 0; row < h; row++)
                    {
                        int dest = ((y + row) * width + x) * 4;
                        int src = row * w * 4;
                        if (c[25] == 0) Buffer.BlockCopy(rect, src, canvas, dest, w * 4);
                        else for (int i = 0; i < w * 4; i += 4)
                        {
                            int inv = 255 - rect[src + i + 3];
                            for (int k = 0; k < 4; k++)
                                canvas[dest+i+k] = (byte)(rect[src+i+k] + (canvas[dest+i+k] * inv + 127) / 255);
                        }
                    }
                    var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, canvas, width * 4);
                    result.Freeze();
                    int denominator = Short(c[22..]);
                    frames.Add((result, Short(c[20..]) * 1000 / (denominator == 0 ? 100 : denominator)));
                    if (previous != null) canvas = previous;
                    else if (c[24] == 1)
                        for (int row = 0; row < h; row++) Array.Clear(canvas, ((y + row) * width + x) * 4, w * 4);
                    parts.SetLength(0);
                }
                if (kind.SequenceEqual("IEND"u8)) return frames.Count == count ? new(frames.ToArray(), loops) : null;
                if (length != 26) return null;
                control = data.ToArray();
            }
            else if (control != null && kind.SequenceEqual("IDAT"u8)) parts.Write(file, p, length + 12);
            else if (control != null && kind.SequenceEqual("fdAT"u8) && length >= 4) Chunk(parts, "IDAT"u8, data[4..]);
            p += length + 12;
        }
        return null;
    }

    /// <summary>Zapisuje blok PNG z przeliczoną sumą CRC po zmianie typu lub wymiarów.</summary>
    internal static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> value = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(value, data.Length);
        output.Write(value);
        output.Write(type);
        output.Write(data);
        uint crc = uint.MaxValue;
        foreach (byte b in type) crc = Update(crc, b);
        foreach (byte b in data) crc = Update(crc, b);
        BinaryPrimitives.WriteUInt32BigEndian(value, ~crc);
        output.Write(value);
        static uint Update(uint crc, byte b)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xedb88320u : 0u);
            return crc;
        }
    }
}
