using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class ImageTests : TemporaryFolder
{
    private static BitmapSource Pixels() => BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null,
        new byte[] { 0, 0, 255, 255, 255, 0, 0, 128 }, 8);

    [TestMethod]
    [DataRow(".JPG", "JPEG")]
    [DataRow(".jpeg", "JPEG")]
    [DataRow(".pNg", "PNG")]
    public void OverwriteProducesExpectedFormatAndDimensions(string extension, string format)
    {
        string path = Write("zdjęcie" + extension);
        SafeFiles.Save(Pixels(), path);
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Assert.AreEqual(format, decoder switch
        {
            JpegBitmapDecoder => "JPEG",
            PngBitmapDecoder => "PNG",
            _ => "unknown"
        });
        Assert.AreEqual(2, decoder.Frames[0].PixelWidth);
        Assert.AreEqual(1, decoder.Frames[0].PixelHeight);
    }

    [TestMethod]
    public void PngPreservesColorsAndAlpha()
    {
        var image = Pixels();
        string path = At("alpha.png");
        SafeFiles.Save(image, path);
        using var input = File.OpenRead(path);
        var decoded = new PngBitmapDecoder(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        byte[] expected = new byte[8], actual = new byte[8];
        image.CopyPixels(expected, 8, 0);
        new FormatConvertedBitmap(decoded.Frames[0], PixelFormats.Bgra32, null, 0).CopyPixels(actual, 8, 0);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void UnsupportedExtensionLeavesOriginalUnchanged()
    {
        string path = Write("zdjęcie.bmp");
        Assert.ThrowsException<NotSupportedException>(() => SafeFiles.Save(Pixels(), path));
        Assert.AreEqual("oryginał", File.ReadAllText(path));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void InterruptedWriteCleansUpTemporaryFile(bool existing)
    {
        string directory = Folder("zapis");
        string path = existing ? Write("zapis/foto.jpg") : At("zapis/foto.jpg");
        Assert.ThrowsException<IOException>(() => SafeFiles.Write(path, stream =>
        {
            stream.WriteByte(1);
            throw new IOException("Przerwany zapis");
        }));
        Assert.AreEqual(existing ? 1 : 0, Directory.GetFiles(directory).Length);
        if (existing) Assert.AreEqual("oryginał", File.ReadAllText(path));
    }

    [TestMethod]
    public void DestinationCreatedDuringWriteIsNotOverwritten()
    {
        string path = At("jednoczesny.jpg");
        Assert.ThrowsException<IOException>(() => SafeFiles.Write(path, stream =>
        {
            stream.WriteByte(1);
            File.WriteAllText(path, "inny zapis");
        }));
        Assert.AreEqual("inny zapis", File.ReadAllText(path));
    }
}
