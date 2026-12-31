using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public class PrintTests : TemporaryFolder
{
    [TestMethod]
    public async Task TwoCropsOnDifferentPages()
    {
        byte[] pixels = [0,0,255,255, 255,0,0,255];
        var image = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null, pixels, 8);
        var options = new PrintOptions();
        for (int i = 0; i < 2; i++)
        {
            var vm = new PrintViewModel(image, new Int32Rect(i,0,1,1), options);
            if (i == 1) { vm.Format = 2; vm.Landscape = true; }
            var page = vm.Layout;
            Assert.AreEqual(i == 0 ? new Size(210,297) : new Size(210,148), page.Paper);
            Assert.AreEqual(1, page.Image.PixelWidth);
            string file = At(i + ".pdf");
            await Task.Run(() => page.SavePdf(file));
            await using var source = await DocumentSource.OpenAsync(file, false, default);
            var frame = await source.ReadAsync(0, default);
            Assert.AreEqual(page.Paper.Width / page.Paper.Height, (double)frame.PixelWidth / frame.PixelHeight, .002);
            var rgb = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            byte[] color = new byte[4];
            rgb.CopyPixels(new Int32Rect(frame.PixelWidth/2, frame.PixelHeight/2, 1, 1), color, 4, 0);
            CollectionAssert.AreEqual(pixels[(4*i)..(4*i+4)], color);
            rgb.CopyPixels(new Int32Rect(1,1,1,1), color, 4, 0);
            CollectionAssert.AreEqual(new byte[] {255,255,255,255}, color);
        }
    }
}
