using System.IO.Compression;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class DocumentTests : TemporaryFolder
{
    private static readonly byte[] Pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [TestMethod]
    public void DocumentDependenciesAreRequiredFromVersion270()
    {
        foreach (var name in new[] { "SharpCompress.dll", "pdfium.dll", "PDFium.Licenses.zip" })
        {
            Assert.IsFalse(InstallationService.RequiredFor(new Version(2, 4, 2)).Contains(name));
            Assert.IsTrue(InstallationService.RequiredFor(new Version(2, 7, 0)).Contains(name));
        }
    }

    [TestMethod]
    public async Task ZipIsReadOnlyAndSkipsOtherFiles()
    {
        string path = At("przykład.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            foreach (string key in new[] { "katalog/żółć.PNG", "../outside.png", "tekst.txt" })
            {
                using var output = zip.CreateEntry(key).Open();
                output.Write(Pixel);
            }
        }
        byte[] before = File.ReadAllBytes(path);
        await using (var source = await DocumentSource.OpenAsync(path, true, default))
        {
            Assert.AreEqual(2, source.Items.Length);
            await Assert.ThrowsAsync<OperationCanceledException>(() => source.ReadAsync(0, new CancellationToken(true)));
            Assert.IsTrue(source.Items.Contains("katalog/żółć.PNG"));
            for (int i = 0; i < 2; i++) Assert.AreEqual(1, (await source.ReadAsync(i, default)).PixelWidth);
            await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => source.ReadAsync(2, default));
        }
        CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        File.Move(path, At("nowy.zip"));
    }

    [TestMethod]
    public async Task SolidSevenZipCanGoBack()
    {
        // Dwa własne obrazy 1 × 1 spakowane narzędziem bsdtar w formacie 7z.
        string path = At("solid.7z");
        File.WriteAllBytes(path, Convert.FromBase64String("N3q8ryccAAM9qkxouQAAAAAAAAAhAAAAAAAAACFAtc4ARJQFxHon9vfuiY5QkIizqtVQIJYzd/bA+R3S6X3j6LA0wcEm9qxgZhygXLrtAspRWBWCb0v5vuaTyUFO1ZPne0Gu4aQ3X/s24AAAAIEzB64P0oDrvUDAkNNDxOH56LIAWSk2ijgha9/H6q31PPn64UbvOotf7s1kx/n9C0FSKs7hg+ICxRoMVjfrut3zOk8AVL2SmxgYxBeq/faDgfVIDSRoZqsXP2h+IcvIhk7HmCqjsCtf/fnJABcGSwEJbgAHCwEAASMDAQEFXQAAgAAMgJsKAQ0ZRSMAAA=="));
        await using var source = await DocumentSource.OpenAsync(path, true, default);
        Assert.AreEqual(2, source.Items.Length);
        foreach (int i in new[] { 1, 0, 1 }) Assert.IsTrue((await source.ReadAsync(i, default)).IsFrozen);
    }

    [TestMethod]
    public async Task RarStoredImage()
    {
        // Minimalne archiwum RAR 4, metoda Store. Nie wymaga instalacji WinRAR.
        string path = At("sample.rar");
        using (var file = new BinaryWriter(File.Create(path)))
        {
            void Block(byte type, ushort flags, byte[] payload)
            {
                using var stream = new MemoryStream();
                using var header = new BinaryWriter(stream);
                header.Write(type);
                header.Write(flags);
                header.Write((ushort)(payload.Length + 7));
                header.Write(payload);
                byte[] bytes = stream.ToArray();
                file.Write((ushort)ExifBlock.PngCrc([], bytes));
                file.Write(bytes);
            }
            file.Write("Rar!\x1a\x07\0"u8);
            Block(0x73, 0, new byte[6]);
            using var data = new MemoryStream();
            using var entry = new BinaryWriter(data);
            entry.Write(Pixel.Length);
            entry.Write(Pixel.Length);
            entry.Write((byte)2);
            entry.Write(ExifBlock.PngCrc([], Pixel));
            entry.Write(0x58210000);
            entry.Write((byte)20);
            entry.Write((byte)0x30);
            entry.Write((ushort)5);
            entry.Write(32);
            entry.Write("a.png"u8);
            Block(0x74, 0x8000, data.ToArray());
            file.Write(Pixel);
            Block(0x7b, 0, []);
        }
        await using var source = await DocumentSource.OpenAsync(path, true, default);
        Assert.AreEqual("a.png", source.Items.Single());
        Assert.AreEqual(1, (await source.ReadAsync(0, default)).PixelHeight);
    }
}
