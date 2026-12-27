using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Czyta tekst PNG, pomijając strumienie pikseli również przed metadanymi.</summary>
internal static class PngText
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal const int Limit = 2 * 1024 * 1024;

    internal static Dictionary<string, string> Read(Stream file)
    {
        file.Position = 0;
        Span<byte> header = stackalloc byte[8];
        file.ReadExactly(header);
        if (!header.SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})) throw new InvalidDataException();
        Dictionary<string, string> fields = new(StringComparer.OrdinalIgnoreCase);
        int encoded = Limit * 2, remaining = Limit;
        while (true)
        {
            file.ReadExactly(header);
            int length = BinaryPrimitives.ReadInt32BigEndian(header);
            var type = header[4..];
            if (length < 0 || length > file.Length - file.Position - 4) throw new InvalidDataException();
            if (type.SequenceEqual("IEND"u8)) return fields;
            if (!type.SequenceEqual("tEXt"u8) && !type.SequenceEqual("iTXt"u8) && !type.SequenceEqual("zTXt"u8))
            {
                file.Position += length + 4L;
                continue;
            }
            if (length > encoded) throw new InvalidDataException(Txt.Get("Message.TextBlockLimitExceeded"));
            encoded -= length;
            byte[] data = new byte[length];
            file.ReadExactly(data);
            file.ReadExactly(header[..4]);
            if (ExifBlock.PngCrc(type, data) != BinaryPrimitives.ReadUInt32BigEndian(header))
                throw new InvalidDataException();
            ReadOnlySpan<byte> body = data;
            string key = Encoding.Latin1.GetString(Take(ref body));
            if (key.Length is < 1 or > 79) throw new InvalidDataException();
            if (key.ToLowerInvariant() is "negative prompt" or "negative_prompt" or "negativeprompt")
                key = "negative";
            if (key.ToLowerInvariant() is not ("parameters" or "prompt" or "workflow" or "negative")) continue;
            bool international = type.SequenceEqual("iTXt"u8);
            bool compressed = type.SequenceEqual("zTXt"u8);
            if (international)
            {
                if (body.Length < 2 || body[0] > 1 || body[1] != 0) throw new InvalidDataException();
                compressed = body[0] == 1;
                body = body[2..];
                Take(ref body); // język
                Take(ref body); // tłumaczenie klucza
            }
            else if (compressed)
            {
                if (body.IsEmpty || body[0] != 0) throw new InvalidDataException();
                body = body[1..];
            }
            if (compressed) body = Expand(body, remaining);
            if (body.Length > remaining) throw TooLarge();
            remaining -= body.Length;
            if (body.Contains((byte)0)) throw new InvalidDataException();
            string value;
            try { value = Utf8.GetString(body); }
            catch (DecoderFallbackException) when (!international) { value = Encoding.Latin1.GetString(body); }
            if (!string.IsNullOrWhiteSpace(value)) fields[key] = value;
        }
    }

    private static ReadOnlySpan<byte> Take(ref ReadOnlySpan<byte> data)
    {
        int end = data.IndexOf((byte)0);
        if (end < 0) throw new InvalidDataException();
        var value = data[..end];
        data = data[(end + 1)..];
        return value;
    }

    private static InvalidDataException TooLarge() => new(Txt.Get("Message.AiTextExceeds2Mib"));

    /// <summary>Limit jest wspólny dla wszystkich pól i obowiązuje już podczas rozpakowywania.</summary>
    private static byte[] Expand(ReadOnlySpan<byte> body, int remaining)
    {
        if (body.Length < 8) throw new InvalidDataException();
        using var source = new CompressedText(body.ToArray());
        using var zlib = new ZLibStream(source, CompressionMode.Decompress);
        using var result = new MemoryStream();
        byte[] buffer = new byte[8192];
        int count;
        while ((count = zlib.Read(buffer)) > 0)
        {
            if (count > remaining) throw TooLarge();
            result.Write(buffer, 0, count);
            remaining -= count;
        }
        return result.ToArray();
    }

    /// <summary>Żądanie dalszych bajtów przed sygnałem końca zlib oznacza ucięty blok.</summary>
    private sealed class CompressedText(byte[] data) : MemoryStream(data)
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            Position == Length && count > 0 ? throw new InvalidDataException() : base.Read(buffer, offset, count);

        public override int Read(Span<byte> buffer) =>
            Position == Length && !buffer.IsEmpty ? throw new InvalidDataException() : base.Read(buffer);
    }
}
