

using CommunityToolkit.Mvvm.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Reprezentuje plik i dane jego podglądu na liście.</summary>
public partial class FileCom : ObservableObject
{

    /// <summary>Ścieżka pliku.</summary>
    public string Path { get; set; } = string.Empty;
    //public string Name { get; set; } = string.Empty;
    /// <summary>Rozszerzenie nazwy pliku.</summary>
    public string Extension { get; set; } = string.Empty;
    /// <summary>Ikona typu pliku.</summary>
    public ImageSource? Icon { get; set; }
    /// <summary>Rozmiar do wyświetlenia.</summary>
    public string Size { get; set; } = string.Empty;
    /// <summary>Tekstowa wartość rozmiaru źródłowego.</summary>
    public string RealSize { get; set; } = string.Empty;
    /// <summary>Identyfikator pliku w widoku.</summary>
    public string File { get; set; } = string.Empty;
    //dodać rozmiar i czas tworzenia
    //zobaczyć co z FileInfo można zaimportować
    //jak by się dało z fileinfo wyeksportować do listy lub tablicy a tu zaimportować to
    //lista by była chyba lepsza
    
    /// <summary>Nazwa widoczna na liście.</summary>
    [ObservableProperty]
    private string _Name;

    /// <summary>Ścieżka grafiki zastępczej przy błędzie odczytu.</summary>
    public string maska = string.Empty;
    /// <summary>Obraz wyświetlany na liście.</summary>
    [ObservableProperty]
    private ImageSource image;
    //dodać typ odpowiadający za plik filmu o ile taki jest

    /// <summary>Stan zaznaczenia elementu.</summary>
    [ObservableProperty]
    private bool isSelected = false;
        
    /// <summary>Zwraca ścieżkę pliku.</summary>
    public override string ToString() => Path;
    /// <summary>Token anulowania odczytu.</summary>
    private CancellationToken ctoken;

    /// <summary>Czyści dane elementu i odwołania do grafiki.</summary>
    public void Clear()
    {
        //Select  = false;
        Path = string.Empty;
        Name = string.Empty;
        Extension = string.Empty;
        Icon = null;
        Size = string.Empty;
        RealSize = string.Empty;
        File = string.Empty;
        //dodać resztę właściwości do wyczyszczenia
    }


    /// <summary>Przygotowuje element listy dla podanej ścieżki.</summary>
    public FileCom(string path)
    {
        Path = path;
        //_streamSource = new FileStream(path, FileMode.Open, FileAccess.Read);
        //_source = new Uri(path);       
        Name = System.IO.Path.GetFileName(path);
        Image = CreateEmtpyBitmapSource();
    }

    /// <summary>Tworzy przezroczystą bitmapę zastępczą.</summary>
    public static BitmapSource CreateEmtpyBitmapSource()
    {
        return BitmapImage.Create(16, 16, 96, 96, PixelFormats.Indexed1,
                    new BitmapPalette([Colors.Transparent]), new byte[32], 2);
    }

    /// <summary>Tworzy pusty obraz do użycia w widoku.</summary>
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

   

    /// <summary>Aktualizuje nazwę pliku w modelu.</summary>
    public void rename(string newName)
    {
        Path = newName;
        Name = newName.Substring(newName.LastIndexOf("\\") + 1);
        _ = Load(new(), false);
    }

    /// <summary>Przypisuje token anulowania.</summary>
    public void AddToken(CancellationToken Ctoken)
    {
        ctoken = Ctoken;
    }

    /// <summary>Wczytuje podgląd, korzystając z grafiki zastępczej w razie błędu.</summary>
    public async Task Load(CancellationToken token = default(CancellationToken), bool x = true)
    {
        bool errored = false;
        if (token.IsCancellationRequested && x)
        {
            //Debug.WriteLine("Load cancelled");
            return;
        }

        if (token == default(CancellationToken) && ctoken != default(CancellationToken))
        {
            token = this.ctoken;
        }
        //this.token = token;
        try
        {
            Image = await Task.Run(() =>
            {
                using (var fileStream = new FileStream(
                    Path, FileMode.Open, FileAccess.Read))
                {
                    try
                    {
                        return Task.FromResult(BitmapFrame.Create(
                            fileStream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
                    }
                    catch (Exception)
                    {
                        errored = true;
                        return Task.FromResult(BitmapFrame.Create(
                           new Uri(maska), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None));
                    }
                }
            });

            if (errored)
            {
                var UriX = new Uri(Path, UriKind.RelativeOrAbsolute);
                BitmapImage MyBitmapImage = new();
                MyBitmapImage.BeginInit();
                MyBitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                MyBitmapImage.UriSource = UriX;
                MyBitmapImage.DecodePixelHeight = 200;
                MyBitmapImage.EndInit();
                Image = MyBitmapImage;
            }
            Image = CreateResizedImage(Image, (int)((200 / Image.Height) * Image.Width), (int)200, 0);

        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine($"zadanie wstrzymane (Task): {ex.Message}");
            //return null; // Return null if loading fails
        }
    }


    /// <summary>Renderuje obraz w podanych wymiarach z marginesem.</summary>
    private static BitmapFrame CreateResizedImage(ImageSource source, int width, int height, int margin)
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
}
