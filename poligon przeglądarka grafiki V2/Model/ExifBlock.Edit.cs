using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Text;

namespace poligon_pezeglądarka_grafiki.Model;

internal sealed record GeoPoint(double Lat, double Lon)
{
    internal string Url => FormattableString.Invariant($"https://www.openstreetmap.org/?mlat={Lat:F6}&mlon={Lon:F6}#map=16/{Lat:F6}/{Lon:F6}");

    internal static GeoPoint? Parse(string latitude, string longitude)
    {
        static double Number(string s) => double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;
        double lat = Number(latitude), lon = Number(longitude);
        return lat is >= -90 and <= 90 && lon is >= -180 and <= 180 ? new(lat, lon) : null;
    }
}

internal sealed record ExifFields(string Author = "", string Description = "", string Rights = "",
    string Taken = "", GeoPoint? Location = null);

internal sealed partial class ExifBlock
{
    internal static ExifBlock Empty() => new([73, 73, 42, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0]);

    internal ExifFields Metadata()
    {
        string ReadText(int tag)
        {
            int p = Field(first, tag, 2, 1, out int n);
            return p < 0 ? "" : Encoding.UTF8.GetString(data, p, n).TrimEnd('\0');
        }
        int gps = checked((int)Value(first, 0x8825));
        GeoPoint? point = gps != 0 && Coordinate(gps, 2, "N", "S", 90) is double lat &&
            Coordinate(gps, 4, "E", "W", 180) is double lon ? new(lat, lon) : null;
        return new(ReadText(315), ReadText(270), ReadText(33432),
            Text(checked((int)Value(first, 0x8769)), 0x9003), point);
    }

    /// <summary>Kopiuje wpisy TIFF bez przesuwania danych aparatu, w tym MakerNote i miniatury.</summary>
    internal byte[] Edit(ExifFields fields)
    {
        var before = Metadata();
        using var buffer = new MemoryStream();
        buffer.Write(data);
        void U16(Span<byte> dest, int value)
        {
            if (littleEndian) BinaryPrimitives.WriteUInt16LittleEndian(dest, checked((ushort)value));
            else BinaryPrimitives.WriteUInt16BigEndian(dest, checked((ushort)value));
        }
        void U32(Span<byte> dest, int value)
        {
            if (littleEndian) BinaryPrimitives.WriteUInt32LittleEndian(dest, checked((uint)value));
            else BinaryPrimitives.WriteUInt32BigEndian(dest, checked((uint)value));
        }
        int Append(byte[] bytes)
        {
            if (buffer.Position % 2 != 0) buffer.WriteByte(0);
            int start = checked((int)buffer.Position);
            buffer.Write(bytes);
            return start;
        }
        byte[] Entry(int tag, int type, int count, byte[] payload)
        {
            var entry = new byte[12];
            U16(entry, tag);
            U16(entry.AsSpan(2), type);
            U32(entry.AsSpan(4), count);
            if (payload.Length <= 4) payload.CopyTo(entry, 8);
            else U32(entry.AsSpan(8), Append(payload));
            return entry;
        }
        byte[] Pointer(int tag, int target)
        {
            var bytes = new byte[4];
            U32(bytes, target);
            return Entry(tag, 4, 1, bytes);
        }
        SortedDictionary<int, byte[]> DirectoryAt(int offset)
        {
            var entries = new SortedDictionary<int, byte[]>();
            if (offset == 0) return entries;
            int end = End(offset);
            for (int i = offset + 2; i < end; i += 12)
                if (!entries.TryAdd(Short(i), data[i..(i + 12)]))
                    throw new InvalidDataException(Txt.Get("Message.DamagedExif"));
            return entries;
        }
        int Store(int offset, SortedDictionary<int, byte[]> entries)
        {
            var bytes = new byte[6 + entries.Count * 12];
            U16(bytes, entries.Count);
            int i = 2;
            foreach (var item in entries.Values) { item.CopyTo(bytes, i); i += 12; }
            if (offset != 0) data.AsSpan(End(offset), 4).CopyTo(bytes.AsSpan(i));
            if (offset > 0 && entries.Count == Short(offset))
            {
                bytes.CopyTo(buffer.GetBuffer(), offset);
                return offset;
            }
            return Append(bytes);
        }
        void SetText(SortedDictionary<int, byte[]> entries, int tag, string text)
        {
            if (text.Length == 0) { entries.Remove(tag); return; }
            var bytes = Encoding.UTF8.GetBytes(text + "\0");
            if (bytes.Length > 1024 || text.Contains('\0')) throw new InvalidDataException(Txt.Get("UI.ExTooLong"));
            entries[tag] = Entry(tag, 2, bytes.Length, bytes);
        }
        var root = DirectoryAt(first);
        if (fields.Author != before.Author) SetText(root, 315, fields.Author);
        if (fields.Description != before.Description) SetText(root, 270, fields.Description);
        if (fields.Rights != before.Rights) SetText(root, 33432, fields.Rights);
        if (fields.Taken != before.Taken)
        {
            if (fields.Taken.Length > 0 && !DateTime.TryParseExact(fields.Taken, "yyyy:MM:dd HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new InvalidDataException(Txt.Get("UI.ExBadDate"));
            int offset = checked((int)Value(first, 0x8769));
            var camera = DirectoryAt(offset);
            SetText(camera, 0x9003, fields.Taken);
            root[0x8769] = Pointer(0x8769, Store(offset, camera));
        }
        if (fields.Location != before.Location)
        {
            int oldGps = checked((int)Value(first, 0x8825));
            var gps = DirectoryAt(oldGps);
            // Wyzeruj poprzednie wartości DMS, aby po edycji nie pozostały w osieroconym bloku.
            if (oldGps != 0)
            {
                foreach (int tag in new[] { 2, 4 })
                {
                    int start = Field(oldGps, tag, 5, 8, out int n);
                    if (start < 8 || n != 3) throw new InvalidDataException(Txt.Get("Message.DamagedExif"));
                    Array.Clear(buffer.GetBuffer(), start, 24);
                }
            }
            if (fields.Location is { } location)
            {
                if (!(location.Lat is >= -90 and <= 90 && location.Lon is >= -180 and <= 180))
                    throw new InvalidDataException(Txt.Get("UI.ExBadGps"));
                gps[0] = Entry(0, 1, 4, [2, 3, 0, 0]);
                void SetDegrees(int tag, double value, string hemisphere)
                {
                    long units = (long)Math.Round(Math.Abs(value) * 36000000);
                    var bytes = new byte[24];
                    U32(bytes, (int)(units / 36000000));
                    U32(bytes.AsSpan(4), 1);
                    U32(bytes.AsSpan(8), (int)(units / 600000 % 60));
                    U32(bytes.AsSpan(12), 1);
                    U32(bytes.AsSpan(16), (int)(units % 600000));
                    U32(bytes.AsSpan(20), 10000);
                    SetText(gps, tag - 1, hemisphere);
                    gps[tag] = Entry(tag, 5, 3, bytes);
                }
                SetDegrees(2, location.Lat, location.Lat < 0 ? "S" : "N");
                SetDegrees(4, location.Lon, location.Lon < 0 ? "W" : "E");
                root[0x8825] = Pointer(0x8825, Store(oldGps, gps));
            }
            else
            {
                root.Remove(0x8825);
                Array.Clear(buffer.GetBuffer(), oldGps, End(oldGps) + 4 - oldGps);
            }
        }
        int rootOffset = Store(first, root);
        U32(buffer.GetBuffer().AsSpan(4), rootOffset);
        if (buffer.Length > 16 * 1024 * 1024) throw new InvalidDataException(Txt.Get("Message.ExifBlockTooLarge"));
        return buffer.ToArray();
    }
}
