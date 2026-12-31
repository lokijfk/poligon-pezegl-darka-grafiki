using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class EditorToolsTests : TemporaryFolder
{
    private static BitmapSource Picture(int w, int h)
    {
        byte[] data = new byte[4 * w * h];
        new Random(415).NextBytes(data);
        for (int i = 3; i < data.Length; i += 4) data[i] = 255;
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, data, w * 4);
    }

    private static byte[] Bytes(BitmapSource image)
    {
        byte[] data = new byte[4 * image.PixelWidth * image.PixelHeight];
        EditorTools.Bgra(image).CopyPixels(data, image.PixelWidth * 4, 0);
        return data;
    }

    [TestMethod]
    public void CropFollowsDominantAxisAndStopsAtImageEdges()
    {
        var path = At("crop.png");
        SafeFiles.Save(Picture(160, 120), path);
        var vm = new EditWindowViewModel(path) { CropMode = 3 };
        Size view = new(80, 60);
        Assert.AreEqual(new Int32Rect(0, 0, 160, 90), vm.PreviewSelection(new(0, 0), new(80, 1), view));
        Assert.IsTrue(vm.Selection.IsEmpty);
        vm.Select(new(80, 60), new(-20, 60), view);
        Assert.AreEqual(new Int32Rect(0, 30, 160, 90), vm.Selection);
        vm.CropMode = 1;
        vm.Select(new(20, 10), new(20, 100), view);
        Assert.AreEqual(new Int32Rect(40, 20, 100, 100), vm.Selection);
        vm.CropMode = 0;
        vm.Select(new(80, 60), new(-10, -10), view);
        Assert.AreEqual(new Int32Rect(0, 0, 160, 120), vm.Selection);
    }

    [TestMethod]
    public void ColorSampleHistogramAndHistory()
    {
        var path = At("test.png");
        SafeFiles.Save(BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 10, 20, 30, 120 }, 4), path);
        var vm = new EditWindowViewModel(path);
        Assert.AreEqual(256, vm.Histogram!.PixelWidth);
        vm.Red = 10;
        vm.Green = -10;
        vm.Blue = 20;
        vm.Sample(new(0, 0), new(1, 1));
        Assert.AreEqual("#280A1E", vm.Hex);
        Assert.AreEqual("RGB(40, 10, 30)", vm.Rgb);
        vm.ApplyToneCommand.Execute(null);
        CollectionAssert.AreEqual(new byte[] { 30, 10, 40, 120 }, Bytes(vm.Image!));
        vm.Saturation = -100;
        var gray = Bytes(vm.Image!);
        Assert.IsTrue(gray[0] == gray[1] && gray[1] == gray[2]);
        vm.ResetToneCommand.Execute(null);
        vm.UndoCommand.Execute(null);
        Assert.IsFalse(vm.Dirty);
    }

    [TestMethod]
    public void RatiosAndReverseCrop()
    {
        var path = At("test.png");
        SafeFiles.Save(Picture(160, 120), path);
        var vm = new EditWindowViewModel(path);
        foreach (var (mode, w, h) in new[] { (1,120,120), (2,160,120), (3,160,90), (4,160,80) })
        {
            vm.CropMode = mode;
            vm.RatioX = "2";
            vm.RatioY = "1";
            vm.Select(new(160, 120), new(-20, -10), new(160, 120));
            Assert.AreEqual(new Int32Rect(160 - w, 120 - h, w, h), vm.Selection);
        }
        vm.RatioY = "0";
        vm.Select(new(0, 0), new(160, 120), new(160, 120));
        Assert.IsFalse(vm.CropCommand.CanExecute(null));
    }

    [TestMethod]
    public void FiltersKeepAlphaAndReduceImpulseNoise()
    {
        byte[] pixels = Enumerable.Repeat((byte)100, 36).ToArray();
        pixels[16] = 180;
        var image = BitmapSource.Create(3, 3, 96, 96, PixelFormats.Bgra32, null, pixels, 12);
        foreach (var (filter, expected) in new[] { ("EdNoise", 100), ("EdBlur", 120), ("EdSharpen", 255) })
        {
            var bytes = Bytes(EditorTools.Filter(image, filter, 100));
            Assert.AreEqual(expected, (int)bytes[16]);
            Assert.AreEqual(100, (int)bytes[19]);
        }
    }

    [TestMethod]
    public void FourJpegRotationsPreserveDecodedPixels()
    {
        string path = At("original.jpg");
        SafeFiles.Save(Picture(64, 32), path, 81);
        var before = Bytes(new EditWindowViewModel(path).Image!);
        for (int i = 0; i < 4; i++)
        {
            var vm = new EditWindowViewModel(path);
            vm.RotateRightCommand.Execute(null);
            Assert.IsFalse(string.IsNullOrEmpty(vm.RotationHint));
            vm.SaveTo(path);
            Assert.IsTrue(vm.Status.Contains(vm.RotationHint));
            Assert.AreEqual(i % 2 == 0 ? 32 : 64, new EditWindowViewModel(path).SourceWidth);
        }
        CollectionAssert.AreEqual(before, Bytes(new EditWindowViewModel(path).Image!));
        var adjusted = new EditWindowViewModel(path);
        adjusted.RotateLeftCommand.Execute(null);
        adjusted.Red = 20;
        Assert.AreEqual("", adjusted.RotationHint);
        adjusted.ApplyToneCommand.Execute(null);
        Assert.AreEqual("", adjusted.RotationHint);
        SafeFiles.Save(Picture(31, 32), path);
        var odd = new EditWindowViewModel(path);
        odd.RotateRightCommand.Execute(null);
        Assert.AreEqual("", odd.RotationHint);
    }
}
