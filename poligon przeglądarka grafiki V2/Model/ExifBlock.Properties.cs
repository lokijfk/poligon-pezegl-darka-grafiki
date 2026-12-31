using System.Globalization;
using System.Text;

namespace poligon_pezeglądarka_grafiki.Model;

internal sealed partial class ExifBlock
{
    /// <summary>Kierunek przekształcenia z układu pikseli pliku do układu wyświetlanego.</summary>
    internal string Direction => Orientation switch
    {
        1 => Txt.Get("Message.NoRotation"),
        2 => Txt.Get("Message.HorizontalFlip"),
        3 => Txt.Get("Message.Rotate180"),
        4 => Txt.Get("Message.VerticalFlip"),
        5 => Txt.Get("Message.HorizontalFlipAnd90Left"),
        6 => Txt.Get("Message.Rotate90Right"),
        7 => Txt.Get("Message.HorizontalFlipAnd90Right"),
        8 => Txt.Get("Message.Rotate90Left"),
        _ => Txt.Get("Message.Unknown")
    };

    /// <summary>Sprawdza typ i granice pola TIFF, także gdy wartość mieści się w samym wpisie.</summary>
    private int Field(int directory, int tag, int type, int unit, out int count)
    {
        count = 0;
        if (directory == 0) return -1;
        int end = End(directory);
        for (int i = directory + 2; i < end; i += 12)
        {
            if (Short(i) != tag || Short(i + 2) != type) continue;
            uint n = Long(i + 4);
            if (n is 0 or > 1024) return -1;
            count = (int)n;
            int length = unit * count;
            if (length <= 4) return i + 8;
            uint start = Long(i + 8);
            return (long)start + length <= data.Length ? (int)start : -1;
        }
        return -1;
    }

    /// <summary>Odczytuje tekst ASCII bez końcowego zera.</summary>
    private string Text(int directory, int tag)
    {
        int p = Field(directory, tag, 2, 1, out int count);
        return p < 0 ? "" : Encoding.ASCII.GetString(data, p, count).TrimEnd('\0', ' ').Trim();
    }

    /// <summary>Odczytuje ułamek bez znaku i pomija błędne mianowniki.</summary>
    private double? Fraction(int directory, int tag, int index = 0)
    {
        int p = Field(directory, tag, 5, 8, out int count);
        if (p < 0 || count <= index) return null;
        p += 8 * index;
        return Long(p + 4) == 0 ? null : (double)Long(p) / Long(p + 4);
    }

    /// <summary>Przelicza stopnie, minuty i sekundy na podpisaną współrzędną geograficzną.</summary>
    private double? Coordinate(int gps, int tag, string positive, string negative, int limit)
    {
        string hemisphere = Text(gps, tag - 1);
        if (hemisphere != positive && hemisphere != negative) return null;
        if (Fraction(gps, tag) is not double d || Fraction(gps, tag, 1) is not double m ||
            Fraction(gps, tag, 2) is not double s || m >= 60 || s >= 60) return null;
        double value = d + m / 60 + s / 3600;
        return value > limit ? null : hemisphere == negative ? -value : value;
    }

    /// <summary>Uzupełnia wyłącznie dostępne parametry aparatu i zwraca prawidłową parę GPS.</summary>
    internal string? Describe(List<string> rows)
    {
        rows.Add(Txt.Get("Message.Orientation0", Direction));
        string make = Text(first, 0x10F), model = Text(first, 0x110);
        string camera = model.StartsWith(make, StringComparison.OrdinalIgnoreCase) ? model : $"{make} {model}".Trim();
        if (camera.Length > 0) rows.Add(Txt.Get("UI.Camera") + camera);
        int exif = checked((int)Value(first, 0x8769));
        if (exif > 0)
        {
            var date = Text(exif, 0x9003);
            if (DateTime.TryParseExact(date, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var taken)) rows.Add(Txt.Get("Message.DateTaken", taken));
            var iso = Value(exif, 0x8827);
            if (iso > 0) rows.Add($"ISO {iso}");
            if (Fraction(exif, 0x829D) is double f && f > 0) rows.Add($"f/{f:0.##}");
            if (Fraction(exif, 0x920A) is double mm && mm > 0) rows.Add($"{mm:0.##} mm");
            if (Fraction(exif, 0x829A) is double time && time > 0)
                rows.Add(time < 0.1 ? $"1/{1 / time:0.##} s" : $"{time:0.####} s");
        }
        var fields = Metadata();
        if (fields.Author.Length > 0) rows.Add(Txt.Get("UI.ExAuthor") + " · " + fields.Author);
        if (fields.Description.Length > 0) rows.Add(fields.Description);
        if (fields.Rights.Length > 0) rows.Add("© " + fields.Rights);
        if (fields.Location is not { } point) return null;
        rows.Add(FormattableString.Invariant($"GPS: {point.Lat:F6}, {point.Lon:F6}"));
        return point.Url;
    }
}
