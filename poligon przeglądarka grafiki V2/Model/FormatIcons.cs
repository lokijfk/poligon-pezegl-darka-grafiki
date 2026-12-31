using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Grupa widoczna w ustawieniach i na kolorowym pasku ikony pliku.</summary>
internal enum FormatGroup { Popular, Modern, Raw, Graphics, Icons }

/// <summary>Buduje samodzielne pliki ICO z osadzonego znaku aplikacji. Nie wymaga zapisu w katalogu programu.</summary>
internal static class FormatIcons
{
    private static readonly HashSet<string> RawTypes = new(Services.ImageReader.Raw.Split(','));
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Cache = new();
    internal static FormatGroup Group(string ext) => ext switch
    {
        ".jpg" or ".jpeg" or ".jfif" or ".jpe" or ".bmp" or ".png" or ".gif" or ".tif" or ".tiff" => FormatGroup.Popular,
        ".webp" or ".avif" or ".heic" or ".heif" or ".apng" or ".jxl" or ".qoi" => FormatGroup.Modern,
        ".ico" or ".cur" => FormatGroup.Icons,
        _ when RawTypes.Contains(ext) => FormatGroup.Raw,
        _ => FormatGroup.Graphics
    };

    internal static string ProfileFolder => Path.Combine(Path.GetDirectoryName(PhotoLibrary.DefaultPath)!, "Icons");

    /// <summary>Wczytuje znak z zasobów EXE niezależnie od sposobu rozpakowania aktualizacji.</summary>
    private static Bitmap Logo()
    {
        var assembly = typeof(FormatIcons).Assembly;
        string name = assembly.GetManifestResourceNames().Single(n => n.EndsWith(".ico", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var icon = new Icon(stream, 64, 64);
        return icon.ToBitmap();
    }

    /// <summary>Wszystkie klatki są zapisywane z kanałem alfa, również dla wysokiego DPI.</summary>
    internal static byte[] Create(string ext) => Cache.GetOrAdd(ext, Encode);

    private static byte[] Encode(string ext)
    {
        if (!ImageAssociations.Extensions.Contains(ext)) throw new ArgumentException(nameof(ext));
        using var logo = Logo();
        int[] sizes = [16, 24, 32, 48, 64, 128, 256];
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        var frames = sizes.Select(size => Draw(logo, ext, size)).ToArray();
        for (int i = 0; i < frames.Length; i++)
        {
            writer.Write((byte)sizes[i]);
            writer.Write((byte)sizes[i]);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(frames[i].Length);
            writer.Write(offset);
            offset += frames[i].Length;
        }
        foreach (byte[] frame in frames) writer.Write(frame);
        return output.ToArray();
    }

    private static byte[] Draw(Bitmap logo, string ext, int size)
    {
        string label = ext[1..].ToUpperInvariant();
        using var canvas = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        int diameter = (int)Math.Round(size * .79);
        using var attributes = new ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(logo, new Rectangle((size - diameter) / 2, 0, diameter, diameter),
            0, 0, logo.Width, logo.Height, GraphicsUnit.Pixel, attributes);
        int top = (int)Math.Round(size * .63);
        int d = Math.Max(2, size / 7);
        using var badge = new GraphicsPath();
        badge.AddArc(0, top, d, d, 180, 90);
        badge.AddArc(size - d, top, d, d, 270, 90);
        badge.AddArc(size - d, size - d, d, d, 0, 90);
        badge.AddArc(0, size - d, d, d, 90, 90);
        badge.CloseFigure();
        using var brush = new SolidBrush(Group(ext) switch
        {
            FormatGroup.Popular => Color.FromArgb(29, 66, 133),
            FormatGroup.Modern => Color.FromArgb(0, 104, 93),
            FormatGroup.Raw => Color.FromArgb(153, 57, 8),
            FormatGroup.Graphics => Color.FromArgb(102, 47, 150),
            _ => Color.FromArgb(48, 53, 65)
        });
        g.FillPath(brush, badge);
        using var glyphs = new GraphicsPath();
        using var font = new FontFamily("Segoe UI");
        glyphs.AddString(label, font, (int)FontStyle.Bold, 100, Point.Empty, StringFormat.GenericTypographic);
        var bounds = glyphs.GetBounds();
        float scale = Math.Min(size * .88f / bounds.Width, size * .245f / bounds.Height);
        using var matrix = new Matrix(scale, 0, 0, scale,
            (size - bounds.Width * scale) / 2 - bounds.Left * scale,
            (size + top - bounds.Height * scale) / 2 - bounds.Top * scale);
        glyphs.Transform(matrix);
        g.FillPath(Brushes.White, glyphs);
        using var encoded = new MemoryStream();
        canvas.Save(encoded, ImageFormat.Png);
        return encoded.ToArray();
    }

    /// <summary>Podmienia wyłącznie własną ikonę i dopiero po zapisaniu wszystkich klatek.</summary>
    internal static string Save(string folder, string ext)
    {
        byte[] bytes = Create(ext);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "Poligon" + ext + ".ico");
        if (File.Exists(path) && new FileInfo(path).Length == bytes.Length && File.ReadAllBytes(path).SequenceEqual(bytes))
            return path;
        string temporary = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        return path;
    }
}
