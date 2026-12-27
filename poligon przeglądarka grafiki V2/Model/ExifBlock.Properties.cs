using System.Globalization;
using System.Text;

namespace poligon_pezeglądarka_grafiki.Model;

internal sealed partial class ExifBlock
{
    /// <summary>Kierunek przekształcenia z układu pikseli pliku do układu wyświetlanego.</summary>
    internal string Direction => Orientation switch
    {
        1 => "bez obrotu",
        2 => "odbicie poziome",
        3 => "obrót o 180°",
        4 => "odbicie pionowe",
        5 => "odbicie poziome i 90° w lewo",
        6 => "90° w prawo",
        7 => "odbicie poziome i 90° w prawo",
        8 => "90° w lewo",
        _ => "nieokreślona"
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
        rows.Add($"Orientacja: {Direction}");
        string make = Text(first, 0x10F), model = Text(first, 0x110);
        string camera = model.StartsWith(make, StringComparison.OrdinalIgnoreCase) ? model : $"{make} {model}".Trim();
        if (camera.Length > 0) rows.Add("Aparat: " + camera);
        int exif = checked((int)Value(first, 0x8769));
        if (exif > 0)
        {
            var date = Text(exif, 0x9003);
            if (DateTime.TryParseExact(date, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var taken)) rows.Add($"Wykonano: {taken:dd.MM.yyyy HH:mm:ss}");
            var iso = Value(exif, 0x8827);
            if (iso > 0) rows.Add($"ISO {iso}");
            if (Fraction(exif, 0x829D) is double f && f > 0) rows.Add($"f/{f:0.##}");
            if (Fraction(exif, 0x920A) is double mm && mm > 0) rows.Add($"{mm:0.##} mm");
            if (Fraction(exif, 0x829A) is double time && time > 0)
                rows.Add(time < 0.1 ? $"1/{1 / time:0.##} s" : $"{time:0.####} s");
        }
        int gps = checked((int)Value(first, 0x8825));
        if (gps == 0 || Coordinate(gps, 2, "N", "S", 90) is not double lat ||
            Coordinate(gps, 4, "E", "W", 180) is not double lon) return null;
        rows.Add(FormattableString.Invariant($"GPS: {lat:F6}, {lon:F6}"));
        return FormattableString.Invariant($"https://www.openstreetmap.org/?mlat={lat:F6}&mlon={lon:F6}#map=16/{lat:F6}/{lon:F6}");
    }
}
