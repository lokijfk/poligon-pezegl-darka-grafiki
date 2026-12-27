using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class EditorTests : TemporaryFolder
{
    private static BitmapSource Pixels(int width) => BitmapSource.Create(width, 2, 96, 96, PixelFormats.Bgra32,
        null, Enumerable.Repeat((byte)80, width * 8).ToArray(), width * 4);

    private EditWindowViewModel Open(int width = 4)
    {
        SafeFiles.Save(Pixels(width), At("test.png"));
        return new(At("test.png"));
    }

    private sealed class Decision(DialogChoice result) : poligon_pezeglądarka_grafiki.Services.IDialogService
    {
        public DialogChoice Show(DialogViewModel model) => result;
    }

    [TestMethod]
    public void RefusingOverwriteLeavesFileAndHistoryIntact()
    {
        var path = At("test.png");
        SafeFiles.Save(Pixels(4), path);
        var bytes = File.ReadAllBytes(path);
        var vm = new EditWindowViewModel(path, new Decision(DialogChoice.Cancel));
        vm.RotateRightCommand.Execute(null);
        vm.SaveCommand.Execute(null);
        Assert.IsFalse(vm.RequestClose());
        Assert.IsTrue(vm.Dirty);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
    }

    [TestMethod]
    public void AcceptingCloseWritesEditedImage()
    {
        var path = At("test.png");
        SafeFiles.Save(Pixels(4), path);
        var vm = new EditWindowViewModel(path, new Decision(DialogChoice.Accept));
        vm.RotateRightCommand.Execute(null);
        Assert.IsTrue(vm.RequestClose());
        Assert.IsFalse(vm.Dirty);
        Assert.AreEqual(4, new EditWindowViewModel(path).Image!.PixelHeight);
    }

    [TestMethod]
    public void SepiaPreservesAlphaAndCanBeUndone()
    {
        var vm = Open();
        vm.SepiaCommand.Execute(null);
        byte[] buffer = new byte[32];
        vm.Image!.CopyPixels(buffer, 16, 0);
        CollectionAssert.AreEqual(new byte[] { 75, 96, 108, 80 }, buffer[..4]);
        vm.UndoCommand.Execute(null);
        Assert.IsFalse(vm.Dirty);
        vm.Image.CopyPixels(buffer, 16, 0);
        CollectionAssert.AreEqual(new byte[] { 80, 80, 80, 80 }, buffer[..4]);
    }

    [TestMethod]
    public void ReverseCropAndHistoryBranch()
    {
        var vm = Open();
        vm.Select(new(200, 150), new(-20, 0), new(400, 100));
        vm.CropCommand.Execute(null);
        Assert.AreEqual(2, vm.Image!.PixelWidth);
        vm.UndoCommand.Execute(null);
        Assert.IsFalse(vm.Dirty);
        vm.RedoCommand.Execute(null);
        Assert.AreEqual(2, vm.Image.PixelWidth);
        vm.UndoCommand.Execute(null);
        vm.RotateRightCommand.Execute(null);
        Assert.IsFalse(vm.RedoCommand.CanExecute(null));
        Assert.AreEqual(4, vm.Image.PixelHeight);
    }

    [TestMethod]
    public void ResizeChecksLimitsAndAspect()
    {
        var vm = Open();
        vm.TargetWidth = "8";
        Assert.AreEqual("4", vm.TargetHeight);
        vm.ResizeCommand.Execute(null);
        Assert.AreEqual(8, vm.Image!.PixelWidth);
        vm.KeepRatio = false;
        vm.TargetHeight = "6";
        vm.ResizeCommand.Execute(null);
        Assert.AreEqual(6, vm.Image.PixelHeight);
        vm.TargetWidth = "99999";
        vm.ResizeCommand.Execute(null);
        Assert.AreEqual(8, vm.Image.PixelWidth);
        vm.UndoCommand.Execute(null);
        Assert.AreEqual(4, vm.Image.PixelHeight);
    }

    [TestMethod]
    public void SaveUsesOriginalResolutionAndPreservesAlpha()
    {
        var vm = Open(1600);
        vm.Brightness = 20;
        vm.Contrast = 50;
        Assert.AreEqual(1200, vm.Image!.PixelWidth);
        vm.SaveTo(At("test.png"));
        Assert.IsFalse(vm.Dirty);
        var saved = new EditWindowViewModel(At("test.png"));
        Assert.AreEqual(1600, saved.Image!.PixelWidth);
        byte[] buffer = new byte[1600 * 8];
        saved.Image.CopyPixels(buffer, 6400, 0);
        Assert.AreEqual((byte)80, buffer[3]);
        Assert.AreEqual((byte)107, buffer[0]);
        vm.UndoCommand.Execute(null);
        Assert.IsTrue(vm.Dirty);
        vm.RedoCommand.Execute(null);
        Assert.IsFalse(vm.Dirty);
    }

    [TestMethod]
    public void ExifSurvivesConversionWithoutDoubleRotationAndCanBeRemoved()
    {
        var metadata = new BitmapMetadata("jpg");
        metadata.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
        metadata.SetQuery("/app1/ifd/{ushort=271}", "Poligon");
        var encoder = new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Pixels(4), null, metadata, null));
        using (var stream = File.Create(At("input.jpg"))) encoder.Save(stream);
        var vm = new EditWindowViewModel(At("input.jpg"));
        Assert.AreEqual(4, vm.Image!.PixelHeight);
        vm.SaveTo(At("copy.png"));
        var copy = new EditWindowViewModel(At("copy.png"));
        Assert.AreEqual(4, copy.Image!.PixelHeight);
        copy.SaveTo(At("output.jpg"));
        Assert.AreEqual(1, ExifBlock.Read(At("output.jpg"))!.Orientation);
        using var file = File.OpenRead(At("output.jpg"));
        var frame = new JpegBitmapDecoder(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        Assert.AreEqual("Poligon", ((BitmapMetadata)frame.Metadata).GetQuery("/app1/ifd/{ushort=271}"));
        copy.PreserveExif = false;
        copy.SaveTo(At("private.jpg"));
        Assert.IsNull(ExifBlock.Read(At("private.jpg")));
    }
}
