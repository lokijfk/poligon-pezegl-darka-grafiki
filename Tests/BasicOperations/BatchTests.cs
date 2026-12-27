using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class BatchTests : TemporaryFolder
{
    private sealed class Updates(Action<BatchUpdate>? report = null) : IProgress<BatchUpdate>
    {
        public void Report(BatchUpdate value) => report?.Invoke(value);
    }

    private string Png(string file = "foto.png")
    {
        var path = At(file);
        SafeFiles.Save(BitmapSource.Create(12, 8, 96, 96, PixelFormats.Bgra32, null,
            Enumerable.Repeat((byte)100, 12 * 8 * 4).ToArray(), 48), path);
        return path;
    }

    private static BatchPlan Plan(string[] sources, BatchOptions options) =>
        BatchService.Prepare(sources, options, CancellationToken.None);

    [TestMethod]
    public void RenameKeepsDirectoriesExtensionsAndContent()
    {
        Folder("album");
        var first = Write("album/a.JPG", "a");
        var second = Write("b.png", "b");
        var plan = Plan([second, first], new RenameOptions("Wakacje", 9));
        Assert.IsTrue(File.Exists(first) && File.Exists(second));
        Assert.AreEqual(new BatchResult(2, 0, 0), BatchService.Run(plan, new Updates(), default));
        Assert.AreEqual("b", File.ReadAllText(At("Wakacje_0009.png")));
        Assert.AreEqual("a", File.ReadAllText(At("album/Wakacje_0010.JPG")));
        Assert.IsFalse(File.Exists(first) || File.Exists(second));
    }

    [TestMethod]
    public void CollisionStopsPreviewBeforeFirstRename()
    {
        var paths = new[] { Write("a.png"), Write("b.png") };
        Write("Seria_0002.png");
        Assert.ThrowsExactly<IOException>(() => Plan(paths, new RenameOptions("Seria", 1)));
        Assert.ThrowsExactly<ArgumentException>(() => Plan(paths, new RenameOptions("../inne", 1)));
        Assert.IsTrue(paths.All(File.Exists));
        Assert.IsFalse(File.Exists(At("Seria_0001.png")));
    }

    [TestMethod]
    public void CancelBetweenFilesLeavesRemainingSourcesUntouched()
    {
        var files = new[] { Write("a.png"), Write("b.png"), Write("c.png") };
        var plan = Plan(files, new RenameOptions("Seria", 1));
        using var cts = new CancellationTokenSource();
        var result = BatchService.Run(plan, new Updates(_ => cts.Cancel()), cts.Token);
        Assert.AreEqual(new BatchResult(1, 0, 2), result);
        Assert.IsTrue(File.Exists(At("Seria_0001.png")) && files.Skip(1).All(File.Exists));
    }

    [TestMethod]
    public void CancelDuringWriteRemovesTemporaryFile()
    {
        string target = At("cancel.png");
        using var cts = new CancellationTokenSource();
        Assert.ThrowsExactly<OperationCanceledException>(() => SafeFiles.Write(target, stream =>
        {
            stream.WriteByte(1);
            cts.Cancel();
        }, false, cts.Token));
        Assert.AreEqual(0, Directory.GetFiles(Path.GetDirectoryName(target)!).Length);
    }

    [TestMethod]
    public void ExportReservesDistinctNamesAndRejectsLateCollision()
    {
        Folder("album");
        var output = Folder("export");
        string first = Png(), second = Png("album/foto.png");
        Write("export/foto.png", "stary");
        var plan = Plan([first, second], new ExportOptions(output, false, 6, 90, false));
        Assert.AreNotEqual(plan.Items[0].Target, plan.Items[1].Target);
        File.WriteAllText(plan.Items[0].Target, "nowy");
        Assert.AreEqual(new BatchResult(1, 1, 0), BatchService.Run(plan, new Updates(), default));
        Assert.AreEqual("stary", File.ReadAllText(At("export/foto.png")));
        Assert.AreEqual("nowy", File.ReadAllText(plan.Items[0].Target));
        var image = ViewWindowViewModel.Decode(plan.Items[1].Target, false);
        Assert.AreEqual(6, image.PixelWidth);
        Assert.AreEqual(4, image.PixelHeight);
        var data = new byte[96];
        image.CopyPixels(data, 24, 0);
        Assert.AreEqual((byte)100, data[3]);
        Assert.AreEqual(12, ViewWindowViewModel.Decode(first, false).PixelWidth);
    }

    [TestMethod]
    public void ExportSkipsCorruptAndChangedFilesAndDoesNotEnlarge()
    {
        var bad = Write("bad.png");
        var changed = Png("changed.png");
        var good = Png();
        var plan = Plan([bad, changed, good], new ExportOptions(Folder("out"), true, 1920, 88, false));
        File.WriteAllText(changed, "inny plik");
        Assert.AreEqual(new BatchResult(1, 2, 0), BatchService.Run(plan, new Updates(), default));
        using var stream = File.OpenRead(At("out/foto.jpg"));
        var image = new JpegBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        Assert.AreEqual(12, image.PixelWidth);
        Assert.AreEqual(8, image.PixelHeight);
        Assert.AreEqual(1, Directory.GetFiles(At("out")).Length);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ExportNormalizesOrientationAndHonorsExifChoice(bool preserve)
    {
        var metadata = new BitmapMetadata("jpg");
        metadata.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
        metadata.SetQuery("/app1/ifd/{ushort=271}", "Poligon");
        var encoder = new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(ViewWindowViewModel.Decode(Png(), false), null, metadata, null));
        using (var stream = File.Create(At("source.jpg"))) encoder.Save(stream);
        var plan = Plan([At("source.jpg")], new ExportOptions(Folder("out"), false, 6, 92, preserve));
        Assert.AreEqual(new BatchResult(1, 0, 0), BatchService.Run(plan, new Updates(), default));
        var image = ViewWindowViewModel.Decode(At("out/source.png"), true);
        Assert.AreEqual(4, image.PixelWidth);
        Assert.AreEqual(6, image.PixelHeight);
        var block = ExifBlock.Read(At("out/source.png"));
        if (preserve) Assert.AreEqual(1, block!.Orientation);
        else Assert.IsNull(block);
        Assert.AreEqual(6, ExifBlock.Read(At("source.jpg"))!.Orientation);
    }
}
