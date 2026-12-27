using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;


namespace poligon_pezeglądarka_grafiki.Model;



/// <summary>Tworzy obrazy pomocnicze i aktualizuje dane zdjęcia.</summary>
static internal class PhotoHelper
{

    /// <summary>Odczytuje komentarz z metadanych obrazu.</summary>
    public static String getComment(string inFullPath)
    {
        //DateTime returnDateTime = DateTime.MinValue;
        string Comment = string.Empty;
        try
        {
            FileStream picStream = new FileStream(inFullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            BitmapSource bitSource = BitmapFrame.Create(picStream);
            picStream.Close();
            BitmapMetadata metaData = (BitmapMetadata)bitSource.Metadata;
            //returnDateTime = DateTime.Parse(metaData.DateTaken);
            Comment = metaData.Comment;
        }
        catch
        {
            //do nothing  
        }
        return Comment;
    }

    /// <summary>Tworzy przezroczystą bitmapę o wymiarach 16 na 16 pikseli.</summary>
    public static BitmapSource CreateEmtpyBitmapSource() =>
        BitmapSource.Create(16, 16, 96, 96, PixelFormats.Indexed1,
            new BitmapPalette([Colors.Transparent]), new byte[32], 2);

    /// <summary>Przygotowuje pusty obraz do wyświetlenia.</summary>
    public static BitmapImage GetBitmapImage()
    {
        // before encoding/decoding, check if bitmapSource is already a BitmapImage
        BitmapSource bitmapSource = CreateEmtpyBitmapSource();
        if (!(bitmapSource is BitmapImage bitmapImage))
        {
            bitmapImage = new BitmapImage();

            BmpBitmapEncoder encoder = new BmpBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

            using (MemoryStream memoryStream = new MemoryStream())
            {
                encoder.Save(memoryStream);
                memoryStream.Position = 0;

                bitmapImage.BeginInit();
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.StreamSource = memoryStream;
                bitmapImage.EndInit();
            }
        }

        return bitmapImage;
    }

    /// <summary>Renderuje przeskalowany obraz lub zwraca <see langword="null"/> po błędzie.</summary>
    public static BitmapFrame? CreateResizedImage(ImageSource source, int width, int height, int margin)
    {
        try
        {
            var rect = new Rect(margin, margin, width - margin * 2, height - margin * 2);

            var group = new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.HighQuality);
            group.Children.Add(new ImageDrawing(source, rect));

            var drawingVisual = new DrawingVisual();
            using (var drawingContext = drawingVisual.RenderOpen())
                drawingContext.DrawDrawing(group);

            var resizedImage = new RenderTargetBitmap(
                width, height,         // Resized dimensions
                96, 96,                // Default DPI values
                PixelFormats.Default); // Default pixel format
            resizedImage.Render(drawingVisual);

            return BitmapFrame.Create(resizedImage);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
        return null;
    }

    
    //trzeba pomysleć co zrobić z Path skoro zrobiłem ją właściwość tylko do odczytu
    /// <summary>Aktualizuje dane zdjęcia po zmianie nazwy na dysku.</summary>
    public static void Rename(Photo myImage,string newName)
    {
        myImage.Path = newName;
        myImage.Name = newName.Substring(newName.LastIndexOf("\\") + 1);
        _ = myImage.Load();
    }
}
