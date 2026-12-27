using System.Buffers.Binary;
using System.IO;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Odczytuje EXIF z JPEG, PNG i WebP. Zachowuje prywatne pola aparatu przy zapisie JPEG i PNG.</summary>
internal sealed partial class ExifBlock
{
    /// <summary>Dane oryginału, do których odwołują się przesunięcia w katalogach TIFF.</summary>
    private readonly byte[] data;
    private readonly bool littleEndian;
    private readonly int first;
    /// <summary>Orientacja obrazu przed przekształceniem pikseli.</summary>
    internal int Orientation { get; }

    private ExifBlock(byte[] bytes)
    {
        data = bytes;
        if (bytes.Length < 8) throw new InvalidDataException(Txt.Get("Message.IncompleteExifHeader"));
        littleEndian = bytes.AsSpan(0, 2).SequenceEqual("II"u8);
        if ((!littleEndian && !bytes.AsSpan(0, 2).SequenceEqual("MM"u8)) || Short(2) != 42)
            throw new InvalidDataException(Txt.Get("Message.InvalidExifHeader"));
        first = checked((int)Long(4));
        Orientation = (int)Value(first, 0x112);
    }

    /// <summary>Odczytuje metadane bez ładowania skompresowanych pikseli do pamięci.</summary>
    internal static ExifBlock? Read(string path)
    {
        using var input = File.OpenRead(path);
        return Read(input);
    }

    /// <summary>Nie blokuje wyświetlenia zdjęcia z uszkodzonym EXIF. Przywraca pozycję dekodera.</summary>
    internal static ExifBlock? Preview(Stream input, out bool invalid)
    {
        invalid = false;
        try { return Read(input); }
        catch (Exception ex) when (ex is InvalidDataException or OverflowException or EndOfStreamException)
        {
            invalid = true;
            return null;
        }
        finally { input.Position = 0; }
    }

    private static ExifBlock? Read(Stream input)
    {
        Span<byte> header = stackalloc byte[8];
        if (input.Length < 8) return null;
        input.ReadExactly(header);
        if (header[0] == 255 && header[1] == 216)
        {
            input.Position = 2;
            while (input.Position + 4 <= input.Length && input.ReadByte() == 255)
            {
                int marker;
                do { marker = input.ReadByte(); } while (marker == 255);
                if (marker is -1 or 218 or 217) break;
                input.ReadExactly(header[..2]);
                int length = BinaryPrimitives.ReadUInt16BigEndian(header) - 2;
                if (length < 0) break;
                long end = input.Position + length;
                if (marker == 225 && length >= 6)
                {
                    input.ReadExactly(header[..6]);
                    if (header[..6].SequenceEqual("Exif\0\0"u8)) return ReadBlock(input, length - 6);
                }
                input.Position = end;
            }
        }
        else if (header[..4].SequenceEqual("RIFF"u8) && input.Length >= 12)
        {
            input.ReadExactly(header[..4]);
            if (!header[..4].SequenceEqual("WEBP"u8)) return null;
            while (input.Position + 8 <= input.Length)
            {
                input.ReadExactly(header);
                uint length = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
                if (header[..4].SequenceEqual("EXIF"u8))
                {
                    // Starsze kodery dodawały przed danymi TIFF nagłówek znany z JPEG.
                    if (length >= 6)
                    {
                        input.ReadExactly(header[..6]);
                        if (header[..6].SequenceEqual("Exif\0\0"u8)) length -= 6;
                        else input.Position -= 6;
                    }
                    return ReadBlock(input, checked((int)length));
                }
                input.Position += (long)length + (length & 1);
            }
        }
        else if (header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            while (input.Position + 12 <= input.Length)
            {
                input.ReadExactly(header);
                uint length = BinaryPrimitives.ReadUInt32BigEndian(header);
                if (header[4..].SequenceEqual("eXIf"u8)) return ReadBlock(input, checked((int)length));
                if (header[4..].SequenceEqual("IEND"u8)) break;
                input.Position += length + 4L;
            }
        }
        return null;
    }

    private static ExifBlock ReadBlock(Stream input, int length)
    {
        if (length > input.Length - input.Position) throw new InvalidDataException(Txt.Get("Message.IncompleteExifBlock"));
        if (length > 16 * 1024 * 1024) throw new InvalidDataException(Txt.Get("Message.ExifBlockTooLarge"));
        var bytes = new byte[length];
        input.ReadExactly(bytes);
        return new ExifBlock(bytes);
    }

    private ushort Short(int pos) => littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(pos))
        : BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos));
    private uint Long(int pos) => littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos))
        : BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos));

    /// <summary>Sprawdza zakres katalogu przed odczytem jego dwunastobajtowych wpisów.</summary>
    private int End(int offset)
    {
        if (offset < 8 || offset > data.Length - 6 || (long)offset + 6 + 12 * Short(offset) > data.Length)
            throw new InvalidDataException(Txt.Get("Message.InvalidExifOffset"));
        return offset + 2 + 12 * Short(offset);
    }

    private uint Value(int offset, int tag, byte[]? output = null, int value = 0)
    {
        int end = End(offset);
        for (int i = offset + 2; i < end; i += 12)
        {
            if (Short(i) != tag || Long(i + 4) != 1) continue;
            int pos = i + 8;
            if (Short(i + 2) == 3)
            {
                if (output != null)
                {
                    if (littleEndian) BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(pos), checked((ushort)value));
                    else BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(pos), checked((ushort)value));
                }
                return Short(pos);
            }
            if (Short(i + 2) == 4)
            {
                if (output != null)
                {
                    if (littleEndian) BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(pos), (uint)value);
                    else BinaryPrimitives.WriteUInt32BigEndian(output.AsSpan(pos), (uint)value);
                }
                return Long(pos);
            }
        }
        return 0;
    }

    /// <summary>Aktualizuje istniejące pola geometrii i usuwa nieaktualną miniaturę JPEG po kadrowaniu.</summary>
    private byte[] Updated(int width, int height)
    {
        byte[] copy = (byte[])data.Clone();
        Value(first, 0x112, copy, 1);
        Value(first, 0x100, copy, width);
        Value(first, 0x101, copy, height);
        int exif = checked((int)Value(first, 0x8769));
        if (exif > 0)
        {
            Value(exif, 0xA002, copy, width);
            Value(exif, 0xA003, copy, height);
        }
        int next = End(first);
        int thumbnail = checked((int)Long(next));
        if (thumbnail != 0)
        {
            int start = checked((int)Value(thumbnail, 0x201));
            int size = checked((int)Value(thumbnail, 0x202));
            if (start > 0 && size > 0 && start <= data.Length - size) Array.Clear(copy, start, size);
            Array.Clear(copy, next, 4);
        }
        return copy;
    }

    /// <summary>Wstawia poprawiony blok za nagłówkiem nowo zakodowanego obrazu.</summary>
    internal void Write(Stream destination, MemoryStream encoded, bool jpeg, int width, int height)
    {
        var bytes = Updated(width, height);
        var image = encoded.GetBuffer().AsSpan(0, checked((int)encoded.Length));
        Span<byte> buffer = stackalloc byte[4];
        if (jpeg)
        {
            if (bytes.Length > 65527) throw new InvalidDataException(Txt.Get("Message.ExifIsTooLargeForJpeg"));
            destination.Write(image[..2]);
            destination.Write(new byte[] { 255, 225 });
            BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)(bytes.Length + 8));
            destination.Write(buffer[..2]);
            destination.Write("Exif\0\0"u8);
            destination.Write(bytes);
            destination.Write(image[2..]);
        }
        else
        {
            const int afterHeader = 33;
            destination.Write(image[..afterHeader]);
            BinaryPrimitives.WriteUInt32BigEndian(buffer, (uint)bytes.Length);
            destination.Write(buffer);
            destination.Write("eXIf"u8);
            destination.Write(bytes);
            BinaryPrimitives.WriteUInt32BigEndian(buffer, PngCrc("eXIf"u8, bytes));
            destination.Write(buffer);
            destination.Write(image[afterHeader..]);
        }
    }

    internal static uint PngCrc(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        => ~Crc(Crc(uint.MaxValue, type), data);

    private static uint Crc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
        }
        return crc;
    }
}
