using System.IO.Compression;
using System.Text;

namespace BasicOperations;

[TestClass]
public sealed class PngAiTests
{
    private static byte[] Chunk(string type, string key, string text, bool compressed = false, bool truncate = false)
    {
        using var data = new MemoryStream();
        data.Write(Encoding.ASCII.GetBytes(key + "\0"));
        if (type == "iTXt") data.Write([(byte)(compressed ? 1 : 0), 0, 112, 108, 0, 0]);
        if (type == "zTXt") data.WriteByte(0);
        if (compressed)
        {
            using var zlib = new ZLibStream(data, CompressionLevel.Fastest, true);
            zlib.Write(Encoding.UTF8.GetBytes(text));
        }
        else data.Write(Encoding.UTF8.GetBytes(text));
        byte[] name = Encoding.ASCII.GetBytes(type);
        byte[] body = data.ToArray();
        if (truncate) body = body[..^2];
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(System.Net.IPAddress.HostToNetworkOrder(body.Length));
        writer.Write(name);
        writer.Write(body);
        writer.Write(System.Net.IPAddress.HostToNetworkOrder((int)ExifBlock.PngCrc(name, body)));
        return output.ToArray();
    }

    private static PngAiData Read(params byte[][] chunks)
    {
        using var png = new MemoryStream();
        png.Write([137,80,78,71,13,10,26,10]);
        foreach (var chunk in chunks) png.Write(chunk);
        png.Write([0,0,0,0,73,69,78,68,174,66,96,130]);
        return PngAiData.Read(png);
    }

    [TestMethod]
    [DataRow("iTXt", false)]
    [DataRow("iTXt", true)]
    [DataRow("zTXt", true)]
    [DataRow("tEXt", false)]
    public void Automatic(string type, bool compressed)
    {
        const string text = "Łąka\njesienią\nNegative prompt: mgła\nSteps: 23, Sampler: Euler a, CFG scale: 7, Seed: 42, Model: abc";
        var data = Read(Chunk(type, "parameters", text, compressed));
        Assert.AreEqual("AUTOMATIC1111", data.Status);
        CollectionAssert.AreEqual(new[] { "Łąka\njesienią", "mgła", "23", "Euler a", "7", "42", "abc", text },
            data.Items.Select(i => i.Text).ToArray());
    }

    [TestMethod]
    public void ComfyUsesLinksAndKeepsSource()
    {
        const string json = """
            {"7":{"inputs":{"text":"śnieg"}},"6":{"inputs":{"text":"łąka"}},"4":{"inputs":{"ckpt_name":"abc"}},
             "3":{"class_type":"KSamplerAdvanced","inputs":{"positive":["6",0],"negative":["7",0],"model":["4",0],
             "noise_seed":12345678901234567890,"steps":25,"sampler_name":"euler","cfg":5.5}}}
            """;
        var data = Read(Chunk("zTXt", "workflow", "{}", true), Chunk("iTXt", "prompt", json));
        CollectionAssert.AreEqual(new[] { "łąka", "śnieg", "abc", "12345678901234567890", "25", "euler", "5.5", json, "{}" },
            data.Items.Select(i => i.Text).ToArray());
    }

    [TestMethod]
    public void SeparateNegativeAndIndentedLabel()
    {
        var png = Read(Chunk("iTXt", "prompt", "las"), Chunk("iTXt", "negative_prompt", "mgła"));
        Assert.AreEqual("mgła", png.Negative?.Text);
        Assert.AreEqual("las", png.Items.First().Text);
        var parameters = Read(Chunk("iTXt", "parameters", "las\r  Negative prompt : mgła\rśnieg\rSteps: 14"));
        Assert.AreEqual("mgła\nśnieg", parameters.Negative?.Text);
    }

    [TestMethod]
    public void ComfyIndirectNegativeAndCycle()
    {
        var png = Read(Chunk("iTXt", "prompt", """
            {"1":{"class_type":"KSampler","inputs":{"positive":["1",0],"negative":["2",0]}},
             "2":{"inputs":{"conditioning":["3",0]}},
             "3":{"inputs":{"text":["4",0]}},
             "4":{"inputs":{"value":"mgła"}}}
            """));
        Assert.AreEqual("mgła", png.Negative?.Text);
    }

    [TestMethod]
    public void MissingOrUnrelatedText()
    {
        Assert.AreEqual("Brak danych AI", Read().Status);
        Assert.AreEqual("Brak danych AI", Read(Chunk("tEXt", "Author", "abc")).Status);
    }

    [TestMethod]
    public void DamagedData()
    {
        var chunk = Chunk("tEXt", "parameters", "abc");
        chunk[^1] ^= 1;
        StringAssert.StartsWith(Read(chunk).Status, "Błąd");
        StringAssert.StartsWith(Read(Chunk("zTXt", "parameters", "ucięty", true, true)).Status, "Błąd");
        StringAssert.StartsWith(Read(Chunk("zTXt", "parameters", "invalid compressed text")).Status, "Błąd");
        var broken = Read(Chunk("iTXt", "workflow", "{"));
        StringAssert.StartsWith(broken.Status, "Błąd");
        Assert.AreEqual("{", broken.Items.Single().Text);
    }

    [TestMethod]
    public void LimitIsSharedAfterExpansion()
    {
        var chunk = Chunk("zTXt", "parameters", new string('a', PngText.Limit / 2 + 1), true);
        StringAssert.Contains(Read(chunk, chunk).Status, "2 MiB");
    }
}
