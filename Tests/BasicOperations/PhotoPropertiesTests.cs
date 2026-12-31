using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class PhotoPropertiesTests : TemporaryFolder
{
    private static ulong Fraction(uint value, uint denominator = 1) => ((ulong)denominator << 32) | value;

    private string Sample(int orientation, bool camera = false)
    {
        var path = At("test.jpg");
        var metadata = new BitmapMetadata("jpg");
        const string main = "/app1/ifd/";
        const string gps = main + "gps/";
        const string exif = main + "exif/";
        metadata.SetQuery(main + "{ushort=274}", (ushort)orientation);
        if (camera)
        {
            metadata.SetQuery(main + "{ushort=271}", "Poligon");
            metadata.SetQuery(main + "{ushort=272}", "V2");
            metadata.SetQuery(exif + "{ushort=36867}", "2024:05:16 12:34:56");
            metadata.SetQuery(exif + "{ushort=34855}", (ushort)400);
            metadata.SetQuery(exif + "{ushort=33434}", Fraction(1, 125));
            metadata.SetQuery(exif + "{ushort=33437}", Fraction(4));
            metadata.SetQuery(exif + "{ushort=37386}", Fraction(50));
            metadata.SetQuery(gps + "{ushort=1}", "S");
            metadata.SetQuery(gps + "{ushort=2}", new[] { Fraction(12), Fraction(30), Fraction(0) });
            metadata.SetQuery(gps + "{ushort=3}", "W");
            metadata.SetQuery(gps + "{ushort=4}", new[] { Fraction(42), Fraction(15), Fraction(0) });
        }
        var pixels = BitmapSource.Create(4, 2, 96, 96, PixelFormats.Bgr24, null, new byte[24], 12);
        var encoder = new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pixels, null, metadata, null));
        using var output = File.Create(path);
        encoder.Save(output);
        return path;
    }

    [TestMethod]
    [DataRow(1, "123456")]
    [DataRow(2, "321654")]
    [DataRow(3, "654321")]
    [DataRow(4, "456123")]
    [DataRow(5, "142536")]
    [DataRow(6, "415263")]
    [DataRow(7, "635241")]
    [DataRow(8, "362514")]
    public void OrientationPreservesCorrectCornerOrder(int orientation, string expected)
    {
        var image = BitmapSource.Create(3, 2, 96, 96, PixelFormats.Gray8, null,
            new byte[] { 1, 2, 3, 4, 5, 6 }, 3);
        var rotated = poligon_pezeglądarka_grafiki.Services.ImageEdits.Orient(image, orientation);
        var pixels = new byte[6];
        rotated.CopyPixels(pixels, rotated.PixelWidth, 0);
        Assert.AreEqual(expected, string.Concat(pixels));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WebpExifHandlesPaddingAndOptionalPrefix(bool prefix)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(prefix ? 54 : 48);
        writer.Write("WEBPJUNK"u8);
        writer.Write(1);
        writer.Write((ushort)0);
        writer.Write("EXIF"u8);
        writer.Write(prefix ? 32 : 26);
        if (prefix) writer.Write("Exif\0\0"u8);
        writer.Write("II"u8);
        writer.Write((ushort)42);
        writer.Write(8);
        writer.Write((ushort)1);
        writer.Write((ushort)274);
        writer.Write((ushort)3);
        writer.Write(1);
        writer.Write(8);
        writer.Write(0);
        stream.Position = 0;
        Assert.AreEqual(8, ExifBlock.Preview(stream, out bool invalid)!.Orientation);
        Assert.IsFalse(invalid);
        Assert.AreEqual(0L, stream.Position);
        stream.SetLength(stream.Length - 1);
        Assert.IsNull(ExifBlock.Preview(stream, out invalid));
        Assert.IsTrue(invalid);
        Assert.AreEqual(0L, stream.Position);
    }

    [TestMethod]
    public void ExifEditKeepsCameraOrientationAndImageData()
    {
        string path = Sample(6, true);
        var source = File.ReadAllBytes(path);
        var document = new ExifDocument(path);
        Assert.AreEqual(new GeoPoint(-12.5, -42.25), document.Fields.Location);
        var fields = new ExifFields("Łukasz", "Gdańsk – morze", "© Autor", "2025:03:10 12:34:56", new GeoPoint(54.35, 18.6466));
        string copy = At("copy.jpg");
        document.Save(copy, fields);
        CollectionAssert.AreEqual(source, File.ReadAllBytes(path));
        var saved = new ExifDocument(copy);
        Assert.AreEqual(fields.Author, saved.Fields.Author);
        Assert.AreEqual(fields.Description, saved.Fields.Description);
        Assert.AreEqual(fields.Taken, saved.Fields.Taken);
        Assert.AreEqual(6, ExifBlock.Read(copy)!.Orientation);
        var details = PhotoDetailsViewModel.Read(copy);
        StringAssert.Contains(details.Fields, "ISO 400");
        StringAssert.Contains(details.Fields, "Poligon V2");
        StringAssert.Contains(details.Map!, "mlat=54.350000&mlon=18.646600");
        var edited = File.ReadAllBytes(copy);
        byte[] sos = [255, 218];
        CollectionAssert.AreEqual(source[source.AsSpan().IndexOf(sos)..], edited[edited.AsSpan().IndexOf(sos)..]);
        saved.Save(copy, saved.Fields with { Location = null });
        Assert.IsNull(PhotoDetailsViewModel.Read(copy).Map);
        Assert.AreEqual(6, ExifBlock.Read(copy)!.Orientation);
        Assert.ThrowsExactly<IOException>(() => saved.Save(copy, fields));
    }

    [TestMethod]
    public void ExifEditValidatesDateAndLocation()
    {
        var vm = new ExifEditorViewModel(new ExifDocument(Sample(1)));
        vm.Latitude = "-90,0";
        vm.Longitude = "180";
        Assert.AreEqual(new GeoPoint(-90, 180), vm.Validate().Location);
        foreach (var invalid in new[] { "90.1", "NaN", "", "abc" })
        {
            vm.Latitude = invalid;
            Assert.ThrowsExactly<InvalidDataException>(() => vm.Validate());
        }
        vm.ClearGpsCommand.Execute(null);
        vm.Taken = "2024-02-29 12:00:00";
        Assert.AreEqual("2024:02:29 12:00:00", vm.Validate().Taken);
        vm.Taken = "2025-02-29 12:00:00";
        Assert.ThrowsExactly<InvalidDataException>(() => vm.Validate());
    }

    [TestMethod]
    public void ExifEditAddsPngMetadataAndRejectsDamage()
    {
        string file = At("sample.png");
        SafeFiles.Save(BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4), file);
        var png = File.ReadAllBytes(file);
        var doc = new ExifDocument(file);
        doc.Save(file, new("日本語", Location: new GeoPoint(0, 0)));
        var edited = File.ReadAllBytes(file);
        CollectionAssert.AreEqual(png[33..], edited[^(png.Length - 33)..]);
        Assert.AreEqual("日本語", new ExifDocument(file).Fields.Author);
        Assert.AreEqual(new GeoPoint(0, 0), new ExifDocument(file).Fields.Location);
        edited[50] ^= 1;
        File.WriteAllBytes(file, edited);
        Assert.ThrowsExactly<InvalidDataException>(() => new ExifDocument(file));
        CollectionAssert.AreEqual(edited, File.ReadAllBytes(file));
    }

    [TestMethod]
    public void CameraExposureAndSouthernWesternCoordinates()
    {
        var details = PhotoDetailsViewModel.Read(Sample(6, true));
        Assert.AreEqual("EXIF", details.Status);
        foreach (string field in new[] { "90° w prawo", "Poligon V2", "16.05.2024", "ISO 400", "f/4", "50 mm", "1/125 s" })
            StringAssert.Contains(details.Fields, field);
        StringAssert.Contains(details.Map!, "mlat=-12.500000&mlon=-42.250000");
        StringAssert.Contains(details.File, "4 × 2 px");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    [DataRow(8)]
    public async Task OrientationRespectedInBothViews(int orientation)
    {
        string path = Sample(orientation);
        var before = File.ReadAllBytes(path);
        var photo = new Photo(path);
        await photo.Load();
        Assert.IsTrue(photo.HasExif);
        Assert.AreEqual(orientation >= 5 ? 0.5 : 2, photo.ThumbnailAspect, 0.01);
        var manual = new Photo(path) { AutoRotateExif = false };
        await manual.Load();
        Assert.AreEqual(2, manual.ThumbnailAspect, 0.01);
        Assert.IsTrue(manual.HasExif);
        Assert.AreEqual(orientation >= 5 ? 2 : 4, ViewWindowViewModel.Decode(path, true).PixelWidth);
        Assert.AreEqual(4, ViewWindowViewModel.Decode(path, false).PixelWidth);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
    }

    [TestMethod]
    public async Task NewSelectionReplacesGpsAndHandlesMissingExif()
    {
        var vm = new PhotoDetailsViewModel();
        string source = Sample(8, true);
        await vm.SelectAsync(source);
        Assert.IsTrue(vm.OpenMapCommand.CanExecute(null));
        string plain = At("plain.png");
        SafeFiles.Save(ViewWindowViewModel.Decode(source, false), plain);
        await Task.WhenAll(vm.SelectAsync(source), vm.SelectAsync(plain));
        Assert.AreEqual("Brak EXIF", vm.Info!.Status);
        Assert.IsFalse(vm.OpenMapCommand.CanExecute(null));
        File.Delete(plain);
        await vm.SelectAsync(plain);
        Assert.AreEqual("Nie można odczytać zdjęcia", vm.Info!.Status);
    }
}
