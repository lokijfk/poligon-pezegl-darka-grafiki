using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Sesja edycji jednej wersji pliku. Zastępuje tylko segment APP1 lub blok eXIf.</summary>
internal sealed class ExifDocument
{
    internal string Path { get; }
    internal ExifFields Fields { get; }
    internal bool Editable { get; }
    private readonly ExifBlock original;
    private readonly byte[] fingerprint;
    private readonly bool jpeg;
    private readonly long start, end;

    internal ExifDocument(string path)
    {
        Path = path;
        using var source = File.OpenRead(path);
        original = ExifBlock.Preview(source, out bool invalid) ?? ExifBlock.Empty();
        if (invalid) throw Damaged();
        Fields = original.Metadata();
        Span<byte> header = stackalloc byte[8];
        source.ReadExactly(header);
        jpeg = header[0] == 255 && header[1] == 216;
        bool png = header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Editable = jpeg || png;
        fingerprint = [];
        if (!Editable) return;
        (start, end) = Locate(source, jpeg);
        source.Position = 0;
        fingerprint = SHA256.HashData(source);
    }

    private static InvalidDataException Damaged() => new(Txt.Get("Message.DamagedExif"));

    private static (long Start, long End) Locate(Stream source, bool jpeg)
    {
        source.Position = jpeg ? 2 : 8;
        long from = jpeg ? 2 : 33, to = from;
        Span<byte> h = stackalloc byte[8];
        bool hasPixels = false;
        while (source.Position < source.Length)
        {
            long pos = source.Position;
            source.ReadExactly(h[..(jpeg ? 4 : 8)]);
            if (jpeg)
            {
                if (h[0] != 255) throw Damaged();
                int size = BinaryPrimitives.ReadUInt16BigEndian(h[2..]);
                long next = pos + 2 + size;
                if (size < 2 || next > source.Length) throw Damaged();
                if (h[1] == 0xda) return (from, to);
                if (h[1] == 0xe0 && pos == 2) from = to = next;
                if (h[1] == 0xe1 && size >= 8)
                {
                    source.ReadExactly(h[..6]);
                    if (h[..6].SequenceEqual("Exif\0\0"u8))
                    {
                        if (from != to) throw Damaged();
                        (from, to) = (pos, next);
                    }
                }
                source.Position = next;
            }
            else
            {
                long size = BinaryPrimitives.ReadUInt32BigEndian(h);
                long next = pos + size + 12;
                if (next > source.Length || pos == 8 && (size != 13 || !h[4..].SequenceEqual("IHDR"u8))) throw Damaged();
                if (h[4..].SequenceEqual("IDAT"u8)) hasPixels = true;
                if (h[4..].SequenceEqual("IEND"u8) && hasPixels && size == 0) return (from, to);
                if (h[4..].SequenceEqual("eXIf"u8))
                {
                    if (from != to || size > 16 * 1024 * 1024) throw Damaged();
                    var body = new byte[size];
                    source.ReadExactly(body);
                    source.ReadExactly(h[..4]);
                    if (BinaryPrimitives.ReadUInt32BigEndian(h) != ExifBlock.PngCrc("eXIf"u8, body)) throw Damaged();
                    (from, to) = (pos, next);
                }
                source.Position = next;
            }
        }
        throw Damaged();
    }

    internal void Save(string destination, ExifFields fields)
    {
        if (!Editable) throw new NotSupportedException(Txt.Get("Message.ExifUnsupported"));
        bool replace = System.IO.Path.GetFullPath(Path).Equals(System.IO.Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase);
        var bytes = original.Edit(fields);
        if (jpeg && bytes.Length > 65527) throw new InvalidDataException(Txt.Get("Message.ExifIsTooLargeForJpeg"));
        using var input = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (!SHA256.HashData(input).SequenceEqual(fingerprint)) throw new IOException(Txt.Get("UI.ExChanged"));
        input.Position = 0;
        SafeFiles.Write(destination, output =>
        {
            var chunk = new byte[81920];
            while (input.Position < start)
            {
                int n = (int)Math.Min(chunk.Length, start - input.Position);
                input.ReadExactly(chunk.AsSpan(0, n));
                output.Write(chunk, 0, n);
            }
            Span<byte> header = stackalloc byte[4];
            if (jpeg)
            {
                header[0] = 255;
                header[1] = 225;
                BinaryPrimitives.WriteUInt16BigEndian(header[2..], (ushort)(bytes.Length + 8));
                output.Write(header);
                output.Write("Exif\0\0"u8);
                output.Write(bytes);
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(header, (uint)bytes.Length);
                output.Write(header);
                output.Write("eXIf"u8);
                output.Write(bytes);
                BinaryPrimitives.WriteUInt32BigEndian(header, ExifBlock.PngCrc("eXIf"u8, bytes));
                output.Write(header);
            }
            input.Position = end;
            input.CopyTo(output);
            output.Position = 0;
            var check = ExifBlock.Preview(output, out bool invalid);
            if (invalid || check == null || check.Orientation != original.Orientation) throw Damaged();
            var actual = check.Metadata();
            if ((actual with { Location = null }) != (fields with { Location = null }) ||
                (actual.Location == null) != (fields.Location == null) ||
                actual.Location is { } p && (Math.Abs(p.Lat - fields.Location!.Lat) > 1e-7 ||
                    Math.Abs(p.Lon - fields.Location.Lon) > 1e-7)) throw Damaged();
        }, overwrite: replace);
    }
}
