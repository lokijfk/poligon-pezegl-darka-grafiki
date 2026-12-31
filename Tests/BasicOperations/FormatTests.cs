using ImageMagick;
using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class FormatTests : TemporaryFolder
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ReleaseZipInstallsWithCodecsAndProfileSettings()
    {
        string? path = Environment.GetEnvironmentVariable("POLIGON_TEST_RELEASE_ZIP");
        if (string.IsNullOrEmpty(path)) Assert.Inconclusive("Test wymaga paczki z Build-Release.ps1.");
        string name = BrokerFile.GetProjectName;
        var profile = new ProfileInstallation(Folder("local"));
        string source = Path.GetDirectoryName(GitHubUpdates.Prepare(File.ReadAllBytes(path),
            Version.Parse(InstallationService.Version), At("packages")))!;
        string target = profile.Suggested;
        string ini = Write("old.ini", "[General]\nExtension=.jpe,.qoi");
        SafeFiles.Install(source, target, name, InstallationService.Dependencies, out _, fresh: true, settings: ini);
        profile.Activate(target);
        Assert.AreEqual(target, profile.Target);
        Assert.AreEqual(File.ReadAllText(ini), File.ReadAllText(Path.Combine(target, name + ".ini")));
        foreach (string file in InstallationService.Dependencies)
            Assert.AreEqual(new FileInfo(Path.Combine(source, file)).Length, new FileInfo(Path.Combine(target, file)).Length);
        Assert.IsTrue(File.Exists(Path.Combine(target, "Languages", "pl-PL.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(target, "Poligon.Biblioteka.dll")));
    }

    [TestMethod]
    public void CameraSamples()
    {
        string? folder = Environment.GetEnvironmentVariable("POLIGON_CAMERA_SAMPLES");
        if (string.IsNullOrWhiteSpace(folder)) Assert.Inconclusive("Ustaw POLIGON_CAMERA_SAMPLES na katalog próbek aparatu.");
        var files = Directory.GetFiles(folder);
        Assert.IsTrue(files.Length > 0);
        foreach (var file in files)
        {
            using var input = File.OpenRead(file);
            var full = ImageReader.Read(input, file, out _);
            var small = ImageReader.Read(input, file, out _, height: 200);
            TestContext.WriteLine($"{Path.GetExtension(file)} {full.PixelWidth}×{full.PixelHeight} -> {small.PixelWidth}×{small.PixelHeight}");
            Assert.AreEqual(200, small.PixelHeight);
            Assert.IsTrue(full.PixelHeight >= small.PixelHeight);
        }
    }

    [DataTestMethod]
    [DataRow(".webp")]
    [DataRow(".ico")]
    [DataRow(".cur")]
    [DataRow(".tga")]
    [DataRow(".pcx")]
    [DataRow(".dds")]
    [DataRow(".hdr")]
    [DataRow(".exr")]
    [DataRow(".ppm")]
    [DataRow(".pgm")]
    [DataRow(".pbm")]
    [DataRow(".qoi")]
    [DataRow(".avif")]
    [DataRow(".jxl")]
    [DataRow(".psd")]
    public void ReadAndResize(string extension)
    {
        Assert.IsTrue(ImageReader.Available(extension), extension);
        using var sample = new MagickImage(MagickColors.Orange, 32, 16);
        using var stream = new MemoryStream(sample.ToByteArray(ImageReader.Codec(extension)));
        string path = "zdjęcie" + extension;
        var full = ImageReader.Read(stream, path, out _);
        Assert.AreEqual(32, full.PixelWidth);
        stream.Position = 0;
        var small = ImageReader.Read(stream, path, out _, height: 8);
        Assert.AreEqual(8, small.PixelHeight);
        Assert.AreEqual(16, small.PixelWidth);
    }

    [TestMethod]
    public void SvgRejectsRemoteElements()
    {
        using var svg = new MemoryStream("<svg xmlns='http://www.w3.org/2000/svg' width='32' height='14'><rect width='12' height='8' fill='red'/></svg>"u8.ToArray());
        Assert.AreEqual(32, ImageReader.Read(svg, "a.svg", out _).PixelWidth);
        using var bad = new MemoryStream("<svg><image href='file:///not-an-image'/></svg>"u8.ToArray());
        Assert.ThrowsException<NotSupportedException>(() => ImageReader.Read(bad, "bad.svg", out _));
    }

    [TestMethod]
    public void DetectAnimatedWebP()
    {
        using var frames = new MagickImageCollection();
        frames.Add(new MagickImage(MagickColors.White, 12, 12) { AnimationDelay = 10 });
        frames.Add(new MagickImage(MagickColors.Red, 12, 12) { AnimationDelay = 10 });
        using var input = new MemoryStream(frames.ToByteArray(MagickFormat.WebP));
        Assert.AreEqual(".webp", ImageReader.Identify(input, "bad.jpg"));
        using var playback = ImageReader.WebP(input);
        Assert.IsNotNull(playback);
        Assert.AreEqual(12, playback.Start().PixelWidth);
    }

    [TestMethod]
    public void ProfileHintAndMigrationOnlyAfterCopy()
    {
        var profile = new ProfileInstallation(Folder("Local"));
        Assert.IsTrue(profile.OfferOnce());
        Assert.IsFalse(profile.OfferOnce());
        Directory.CreateDirectory(profile.Legacy);
        string name = BrokerFile.GetProjectName;
        File.WriteAllText(Path.Combine(profile.Legacy, name + ".ini"), "abc");
        Assert.IsFalse(profile.CanMigrate);
        File.WriteAllText(Path.Combine(profile.Legacy, name + ".dll"), "old");
        File.WriteAllText(Path.Combine(profile.Legacy, name + ".exe"), "old");
        Assert.IsTrue(profile.CanMigrate);
        string folder = ProfileInstallation.Destination(Folder("custom"));
        Assert.ThrowsException<IOException>(() => profile.Activate(folder));
        Assert.AreEqual(profile.Legacy, profile.Target);
        Directory.CreateDirectory(Path.Combine(folder, "Config"));
        foreach (var file in InstallationService.Dependencies.Concat([name + ".exe", name + ".dll", name + ".deps.json",
            name + ".runtimeconfig.json", "Config/default.ini"])) File.WriteAllText(Path.Combine(folder, file), "new");
        profile.Activate(folder);
        Assert.IsFalse(profile.CanMigrate);
        Assert.AreEqual(folder, profile.Target);
        Assert.IsTrue(File.Exists(Path.Combine(profile.Legacy, name + ".exe")));
        Assert.ThrowsException<IOException>(() => ProfileInstallation.Destination(folder));
    }

    [TestMethod]
    public void Update222DefaultsOnly()
    {
        const string prefix = "[General]\nExtensionDefaultsVersion=2\nExtension=";
        var old = Write("old.ini", prefix + ".jpg,.jpeg,.bmp,.png,.webp,.avif,.tif,.tiff,.gif");
        var custom = Write("own.ini", prefix + ".png,.webp");
        Assert.AreEqual(BrokerIni.DefaultExtensions, BrokerIni.LoadSettings(old, null).GetValue("General","Extension"));
        Assert.AreEqual(".png,.webp", BrokerIni.LoadSettings(custom, null).GetValue("General","Extension"));
    }
}
