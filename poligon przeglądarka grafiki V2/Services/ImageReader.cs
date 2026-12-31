using ImageMagick;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Wspólny odczyt obrazów. WIC obsługuje zwykłe zdjęcia, Magick.NET dodatkowe formaty.</summary>
internal static class ImageReader
{
    internal const string Raw = ".cr2,.cr3,.nef,.arw,.dng,.orf,.raf,.rw2";
    private static readonly HashSet<string> RawTypes = new(Raw.Split(','));
    private static readonly HashSet<string> Extra = new(Model.BrokerIni.DefaultExtensions.Split(',').Except(
        [".jpg", ".jpeg", ".jpe", ".jfif", ".png", ".apng", ".bmp", ".gif", ".tif", ".tiff"]));

    private static readonly Lazy<HashSet<MagickFormat>> Readers = new(() =>
    {
        ResourceLimits.Width = ResourceLimits.Height = 32768;
        ResourceLimits.Memory = 512UL * 1024 * 1024;
        ResourceLimits.Disk = 0;
        ResourceLimits.ListLength = 256;
        ResourceLimits.Thread = 2;
        return MagickNET.SupportedFormats.Where(f => f.SupportsReading).Select(f => f.Format).ToHashSet();
    });

    internal static MagickFormat Codec(string extension) => extension switch
    {
        ".svg" => MagickFormat.Svg,
        _ => Enum.TryParse<MagickFormat>(extension.TrimStart('.'), true, out var value) ? value : MagickFormat.Unknown
    };

    internal static string ReaderName(string ext) => !Extra.Contains(ext) ? "Windows" :
        !Available(ext) ? "—" : RawTypes.Contains(ext) || ext is ".heic" or ".heif" or ".avif"
            ? "Windows / Magick.NET" : "Magick.NET";

    internal static bool Available(string extension) => !Extra.Contains(extension) || Readers.Value.Contains(Codec(extension));

    /// <summary>Sprawdza podpis przed wyborem dekodera. RAW ma często nagłówek kontenera TIFF.</summary>
    internal static string Identify(Stream input, string path)
    {
        input.Position = 0;
        Span<byte> h = stackalloc byte[32];
        h = h[..input.ReadAtLeast(h, h.Length, false)];
        input.Position = 0;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if ((h.Length >= 4 && h[0] == 137 && h[1..4].SequenceEqual("PNG"u8))) return ".png";
        if (h is [255, 216, 255, ..]) return ".jpg";
        if (h.StartsWith("GIF8"u8)) return ".gif";
        if (h.StartsWith("BM"u8)) return ".bmp";
        if (h.StartsWith("8BPS"u8)) return ".psd";
        if (h.StartsWith("qoif"u8)) return ".qoi";
        if (h.StartsWith("DDS "u8)) return ".dds";
        if (h.StartsWith("#?RADIANCE"u8) || h.StartsWith("#?RGBE"u8)) return ".hdr";
        if (h is [118, 47, 49, 1, ..]) return ".exr";
        if (h is [255, 10, ..] || h is [0, 0, 0, 12, 74, 88, 76, 32, ..]) return ".jxl";
        if (h is [0, 0, 1, 0, > 0, 0, ..] && ext != ".tga") return ".ico";
        if (h is [0, 0, 2, 0, > 0, 0, ..] && ext != ".tga") return ".cur";
        if (h.Length >= 12 && h.StartsWith("RIFF"u8) && h[8..].StartsWith("WEBP"u8)) return ".webp";
        if (RawTypes.Contains(ext)) return ext;
        if (h is [73, 73, 42, 0, ..] or [77, 77, 0, 42, ..]) return ".tiff";
        if (h.Length >= 12 && h[4..].StartsWith("ftyp"u8))
            return h[8..].StartsWith("avi"u8) ? ".avif" : ".heic";
        if (h is [80, 49 or 52, ..]) return ".pbm";
        if (h is [80, 50 or 53, ..]) return ".pgm";
        if (h is [80, 51 or 54, ..]) return ".ppm";
        return ext;
    }

    internal static (BitmapSource Frame, BitmapDecoder? Decoder) Info(Stream stream, string path)
    {
        if (Extra.Contains(Identify(stream, path))) return (Read(stream, path, out _), null);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        return (decoder.Frames[0], decoder);
    }

    /// <summary>Odczytuje wybraną stronę bez zachowania uchwytu do pliku.</summary>
    internal static BitmapSource Read(Stream input, string path, out int pages, int page = 0,
        int width = 0, int height = 0, bool single = false)
    {
        string type = Identify(input, path);
        pages = 1;
        if (Extra.Contains(type))
        {
            if (RawTypes.Contains(type) || type is ".heic" or ".heif" or ".avif")
            {
                try { return Wic(input, width, height); }
                catch (Exception e) when (e is NotSupportedException or FormatException or IOException or
                    System.Runtime.InteropServices.COMException) { input.Position = 0; }
            }
            try
            {
                if (!Available(type)) throw new NotSupportedException(type);
                if (type == ".svg")
                {
                    try { ValidateSvg(input); }
                    catch (XmlException ex) { throw new NotSupportedException("SVG", ex); }
                }
                if (single && type == ".webp" && IsAnimatedWebP(input)) throw Multiple();
                using var source = new MagickImage(input, new MagickReadSettings { Format = Codec(type), FrameCount = 1 });
                if ((long)source.Width * source.Height > 100_000_000) throw new NotSupportedException(type);
                if (width == 0 && height > 0 && (long)source.Width * height > 32768L * source.Height)
                    throw new NotSupportedException(type);
                if (height == 0 && width > 0 && (long)source.Height * width > 32768L * source.Width)
                    throw new NotSupportedException(type);
                if (width > 0 || height > 0)
                    source.Resize(new MagickGeometry((uint)width, (uint)height) { IgnoreAspectRatio = width > 0 && height > 0 });
                return Pixels(source);
            }
            catch (MagickException ex) { throw new NotSupportedException(type, ex); }
        }
        if (type is ".tif" or ".tiff" || single)
        {
            var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            pages = decoder.Frames.Count;
            if (single && (pages != 1 || (type == ".png" && PngAnimation.HasFrames(input)))) throw Multiple();
            if (page < 0 || page >= pages) throw new ArgumentOutOfRangeException(nameof(page));
            if (width == 0 && height == 0)
            {
                var copy = new WriteableBitmap(decoder.Frames[page]);
                copy.Freeze();
                return copy;
            }
            input.Position = 0;
        }
        return Wic(input, width, height);
    }

    private static NotSupportedException Multiple() => new(Txt.Get("Message.ExportSupportsSingleFrameImagesOnly"));

    private static BitmapImage Wic(Stream stream, int width, int height)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = width;
        bitmap.DecodePixelHeight = height;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Zwraca niezależną powierzchnię BGRA do użycia w WPF.</summary>
    private static BitmapSource Pixels(IMagickImage<byte> source)
    {
        if (source.ColorSpace == ColorSpace.CMYK) source.ColorSpace = ColorSpace.sRGB;
        int w = (int)source.Width, h = (int)source.Height;
        using var pixels = source.GetPixels();
        var bitmap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null,
            pixels.ToByteArray(PixelMapping.BGRA)!, w * 4);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Dopuszcza statyczne kształty SVG bez skryptów, encji, plików i odnośników sieciowych.</summary>
    private static void ValidateSvg(Stream input)
    {
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4_000_000
        });
        var root = XDocument.Load(reader).Root;
        if (root?.Name.LocalName != "svg") throw new NotSupportedException("SVG");
        foreach (var node in root.DescendantsAndSelf())
        {
            if (node.Name.LocalName is not ("svg" or "g" or "title" or "desc" or "path" or "rect" or "circle"
                or "ellipse" or "line" or "polyline" or "polygon" or "defs" or "linearGradient" or "radialGradient"
                or "stop" or "clipPath" or "text" or "tspan")) throw new NotSupportedException("SVG");
            foreach (var a in node.Attributes())
            {
                if (a.IsNamespaceDeclaration) continue;
                if (a.Name.LocalName is "href" or "src" or "base" || a.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                    || a.Value.Contains("url", StringComparison.OrdinalIgnoreCase) && !System.Text.RegularExpressions.Regex.IsMatch(
                        a.Value, @"^url\(#[\w-]+\)$") || a.Value.Contains('@') || a.Value.Contains('\\'))
                    throw new NotSupportedException("SVG");
            }
        }
        input.Position = 0;
    }

    internal static bool IsAnimatedWebP(Stream input)
    {
        Span<byte> header = stackalloc byte[21];
        input.Position = 0;
        bool animated = input.ReadAtLeast(header, header.Length, false) == header.Length &&
            header[12..].StartsWith("VP8X"u8) && (header[20] & 2) != 0;
        input.Position = 0;
        return animated;
    }

    internal static FramePlayback? WebP(Stream input)
    {
        if (!IsAnimatedWebP(input) || input.Length > 64 * 1024 * 1024) return null;
        try
        {
            _ = Readers.Value;
            using var frames = new MagickImageCollection(input, MagickFormat.WebP);
            if (frames.Count < 2 || (long)Math.Max(frames[0].Width, frames[0].Page.Width) *
                Math.Max(frames[0].Height, frames[0].Page.Height) * frames.Count > FramePlayback.MaxPixels)
                return null;
            frames.Coalesce();
            if (frames.Any(f => f.Width != frames[0].Width || f.Height != frames[0].Height)) return null;
            return new FramePlayback(frames.Select(f => (Pixels(f), (int)(1000L * f.AnimationDelay /
                Math.Max(1, f.AnimationTicksPerSecond)))).ToArray(), (int)frames[0].AnimationIterations);
        }
        catch (MagickException) { return null; }
    }
}
