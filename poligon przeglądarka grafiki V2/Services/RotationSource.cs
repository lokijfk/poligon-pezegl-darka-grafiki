using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Oryginalny strumień JPEG do obrotu bloków bez ponownej kwantyzacji w GDI+.</summary>
internal sealed class RotationSource(byte[] data)
{
    /// <summary>Oddziela metadane od obrazu. Przy zapisie EXIF wraca wyłącznie na życzenie użytkownika.</summary>
    internal static RotationSource? Capture(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 32 * 1024 * 1024 || file.ReadByte() != 255 || file.ReadByte() != 216) return null;
        using var output = new MemoryStream((int)file.Length);
        output.Write([255, 216]);
        Span<byte> header = stackalloc byte[4];
        bool frame = false;
        while (file.Length - file.Position >= 4)
        {
            file.ReadExactly(header);
            if (header[0] != 255) return null;
            int marker = header[1];
            int length = BinaryPrimitives.ReadUInt16BigEndian(header[2..]) - 2;
            if (length < 0 || length > file.Length - file.Position) return null;
            if (marker is >= 0xe1 and <= 0xef or 0xfe)
            {
                file.Position += length;
                continue;
            }
            output.Write(header);
            if (marker == 0xda)
            {
                if (!frame) return null;
                file.CopyTo(output);
                return new(output.ToArray());
            }
            var segment = new byte[length];
            file.ReadExactly(segment);
            if (marker is 0xc0 or 0xc2)
            {
                if (length < 6 || segment[0] != 8 || segment[5] is not (1 or 3)) return null;
                frame = true;
            }
            output.Write(segment);
        }
        return null;
    }

    /// <summary>Najpierw wykonuje transformację w pamięci, następnie zapisuje przez plik tymczasowy.</summary>
    internal bool Save(string path, int turns, ExifBlock? exif)
    {
        using var input = new MemoryStream(data);
        using var encoded = new MemoryStream();
        int w, h;
        try
        {
            using var image = Image.FromStream(input);
            if (image.Width % 16 != 0 || image.Height % 16 != 0) return false;
            w = turns % 2 == 0 ? image.Width : image.Height;
            h = turns % 2 == 0 ? image.Height : image.Width;
            if (turns == 0) encoded.Write(data);
            else
            {
                var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                var rotation = turns switch
                {
                    1 => EncoderValue.TransformRotate90,
                    2 => EncoderValue.TransformRotate180,
                    _ => EncoderValue.TransformRotate270
                };
                using var options = new EncoderParameters(1);
                options.Param[0] = new EncoderParameter(Encoder.Transformation, (long)rotation);
                image.Save(encoded, codec, options);
                encoded.Position = 0;
                using var check = Image.FromStream(encoded);
                if (check.Width != w || check.Height != h) return false;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.ExternalException or NotSupportedException)
        { return false; }
        SafeFiles.Write(path, stream =>
        {
            encoded.Position = 0;
            if (exif == null) encoded.CopyTo(stream);
            else exif.Write(stream, encoded, true, w, h);
        });
        return true;
    }
}
