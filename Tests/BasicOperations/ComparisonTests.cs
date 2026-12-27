using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class ComparisonTests : TemporaryFolder
{
    private static ComparisonPhoto Photo(int width, int height)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray8, null,
            new byte[width * height], width);
        bitmap.Freeze();
        var photo = new ComparisonPhoto("test.png") { Image = bitmap };
        photo.Resize(new Size(400, 400), new DpiScale(1, 1));
        return photo;
    }

    [TestMethod]
    public void PortraitAndLandscapeKeepTheirProportions()
    {
        var a = Photo(800, 400);
        var b = Photo(300, 600);
        Assert.AreEqual(100, a.Top);
        Assert.AreEqual(100, b.Left);
        var position = a.ZoomAt(new Point(120, 200), 3);
        a.Apply(position);
        b.Apply(position);
        Assert.AreEqual(120, a.Left + 0.3 * a.Width, 0.001);
        Assert.AreEqual(2, a.Width / a.Height);
        Assert.AreEqual(0.5, b.Width / b.Height);
        a.Apply(a.Pan(new Vector(-10000, 10000)));
        Assert.AreEqual(400 - a.Width, a.Left);
        Assert.AreEqual(0, a.Top);
    }

    [TestMethod]
    public void ActualSizeSurvivesMonitorChange()
    {
        var photo = Photo(801, 503);
        photo.Apply(ComparisonPosition.Actual);
        photo.ChangeDpi(new DpiScale(1.5, 1.5));
        Assert.AreEqual(801, photo.Width * 1.5, 0.001);
        Assert.AreEqual(503, photo.Height * 1.5, 0.001);
        Assert.AreEqual(Math.Round(photo.Left * 1.5), photo.Left * 1.5, 0.001);
    }

    [TestMethod]
    public async Task BrokenFileDoesNotPreventOpeningTheOtherPhoto()
    {
        var bad = new ComparisonPhoto(Write("broken.png"));
        var good = new ComparisonPhoto(At("ok.png"));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Photo(80, 40).Image!));
        using (var output = File.Create(good.FilePath)) encoder.Save(output);
        await bad.LoadAsync(true, default);
        await good.LoadAsync(true, default);
        Assert.IsNull(bad.Image);
        StringAssert.Contains(bad.Status, "Nie można");
        Assert.AreEqual(80, good.Image!.PixelWidth);
        using var unlocked = File.Open(good.FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [TestMethod]
    public async Task CancelledComparisonDoesNotKeepDecodedImage()
    {
        var closed = new ComparisonPhoto(At("missing.png"));
        await closed.LoadAsync(true, new CancellationToken(true));
        Assert.IsNull(closed.Image);
    }
}
