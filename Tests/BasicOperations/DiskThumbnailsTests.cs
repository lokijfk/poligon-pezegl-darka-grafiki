using poligon_pezeglądarka_grafiki.Services;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class DiskThumbnailsTests : TemporaryFolder
{
    private static readonly CachePolicy Default = new(true, 2, 90, true, true);

    private static BitmapSource Sample()
    {
        byte[] pixels = new byte[201 * 200 * 4];
        new Random(17).NextBytes(pixels);
        var image = BitmapSource.Create(201, 200, 96, 96, PixelFormats.Bgra32, null, pixels, 804);
        image.Freeze();
        return image;
    }

    [TestMethod]
    public async Task ReopenPreservesPixelsAndExifAndRejectsChangedSource()
    {
        string path = Write("żółć ' 1.jpg");
        var key = new DiskThumbnails.Key(path, true, 10, 23, 1);
        var image = Sample();
        using (var first = new DiskThumbnails(At("cache")))
        {
            await first.ConfigureAsync(Default);
            first.Save(key, image, true);
        }
        using var disk = new DiskThumbnails(At("cache"));
        await disk.ConfigureAsync(Default);
        var hit = disk.Find(key);
        Assert.IsTrue(hit is { HasExif: true, Image.IsFrozen: true });
        byte[] before = new byte[804 * 200], after = new byte[before.Length];
        image.CopyPixels(before, 804, 0);
        hit.Value.Image.CopyPixels(after, 804, 0);
        CollectionAssert.AreEqual(before, after);
        Assert.IsNull(disk.Find(key with { Rotate = false }));
        Assert.IsNull(disk.Find(key with { Stamp = 11 }));
        Assert.IsNull(disk.Find(key with { Size = 24 }));
        Assert.AreEqual(0L, disk.Stats(clear: true)?.Count);
        disk.Save(key, image, true);
        Assert.AreEqual(0L, disk.Stats()?.Count);
        Assert.AreEqual("oryginał", File.ReadAllText(path));
    }

    [TestMethod]
    public async Task LimitEvictionExpiryAndMissingFiles()
    {
        using var disk = new DiskThumbnails(At("cache"));
        await disk.ConfigureAsync(Default with { Evict = false });
        var image = Sample();
        var key = new DiskThumbnails.Key(Write("first.jpg"), false, 1, 1, disk.Generation);
        disk.Save(key, image, false);
        for (int i = 0; i < 32; i++) disk.Save(key with { Path = Write($"{i}.png") }, image, false);
        Assert.IsTrue(disk.Stats() is { Count: > 0 and < 33, Bytes: <= 2097152 }, disk.Stats().ToString());
        Assert.IsNotNull(disk.Find(key));
        await disk.ConfigureAsync(Default);
        for (int i = 0; i < 10; i++) disk.Save(key with { Path = Write($"b{i}.png"), Generation = disk.Generation }, image, false);
        Assert.IsNull(disk.Find(key with { Generation = disk.Generation }));
        Assert.IsTrue(disk.Stats() is { Count: > 0, Bytes: <= 2097152 });
        disk.Stats(true);
        disk.Save(key with { Generation = disk.Generation }, image, false);
        File.Delete(key.Path);
        await disk.ConfigureAsync(Default with { Missing = false });
        Assert.AreEqual(1L, disk.Stats()?.Count);
        await disk.ConfigureAsync(Default);
        Assert.AreEqual(0L, disk.Stats()?.Count);
        disk.Save(key with { Generation = disk.Generation, Path = Write("old.png") }, image, false);
        using (var db = new ThumbnailDatabase(Directory.GetFiles(disk.Folder, "*.sqlite").Single()))
            db.Execute("UPDATE thumbs SET used=1");
        await disk.ConfigureAsync(Default);
        Assert.AreEqual(0L, disk.Stats()?.Count);
    }

    [TestMethod]
    public async Task DisabledAndDamagedDatabase()
    {
        using var disk = new DiskThumbnails(At("cache"));
        await disk.ConfigureAsync(Default with { Enabled = false });
        Assert.IsFalse(Directory.Exists(disk.Folder));
        await disk.ConfigureAsync(Default);
        string file = Directory.GetFiles(disk.Folder, "*.sqlite").Single();
        disk.Dispose();
        File.WriteAllText(file, "broken database");
        using var restored = new DiskThumbnails(disk.Folder);
        await restored.ConfigureAsync(Default);
        var key = new DiskThumbnails.Key(Write("sample.png"), false, 1, 1, restored.Generation);
        restored.Save(key, Sample(), false);
        Assert.IsNotNull(restored.Find(key));
    }
}
