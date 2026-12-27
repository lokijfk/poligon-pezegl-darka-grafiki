

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Net.Mime.MediaTypeNames;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Udostępnia obraz roboczy i polecenia edytora.</summary>
public partial class EditWindowViewModel : ObservableObject
{
    // zmiana podejścia
    // osobno obraz do edycji i jego kopia jako obraz wyświetlany
    // ten do edycji ma być zapisywany i z niego są brane dane do zmiany rozmiaru
    /// <summary>Tytuł okna z bieżącą nazwą pliku.</summary>
    public string WindowTitle => $"Edytor - {System.IO.Path.GetFileName(path)}";
    //[ObservableProperty]
    //private BitmapImage myBitmapImage = new();
    /// <summary>Obraz wyświetlany po ostatniej operacji.</summary>
    [ObservableProperty]
    private ImageSource? _Image;

    /// <summary>Źródło pikseli do następnego przekształcenia lub zapisu.</summary>
    private BitmapSource? destImage;
    /// <summary>Szerokość obrazu w edytorze.</summary>
    [ObservableProperty]
    double myWidth;
    /// <summary>Wysokość obrazu w edytorze.</summary>
    [ObservableProperty]
    double myHeight;

    /// <summary>Określa, czy edytor zapisał obraz na dysku.</summary>
    [ObservableProperty]
    private bool isSaved = false;
    /// <summary>Ścieżka bieżącego pliku, aktualizowana po zapisie.</summary>
    private string path = string.Empty;

    #region konstruktory

    /// <summary>Otwiera wskazany plik, jeśli istnieje.</summary>
    public EditWindowViewModel(string path)
    {
        if ((path != null) && (File.Exists(path)))
        {
            this.path = path;
            LoadImageX(path);
        }
        
    }

    /// <summary>Wczytuje obraz do pamięci bez korzystania z poprzedniej wersji w pamięci podręcznej.</summary>
    private void LoadImageX(string path)
    {        
        BitmapImage MyBitmapImage = new();
        MyBitmapImage.BeginInit();
        MyBitmapImage.CacheOption = BitmapCacheOption.OnLoad;
        MyBitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        MyBitmapImage.UriSource = new Uri(path, UriKind.RelativeOrAbsolute);
        MyBitmapImage.EndInit();
        //if ((MyBitmapImage.Height <= 300) || (MyBitmapImage.Width <= 300))
        //{
        //    MyHeight = MyBitmapImage.Height;
        //}
        //else
        //{
        //    MyHeight = double.NaN;
        //}
        Image = MyBitmapImage;
        destImage = MyBitmapImage;
    }
    
    #endregion konstruktory

    #region metody

    /// <summary>Po potwierdzeniu zastępuje bieżący plik.</summary>
    [RelayCommand]
    private void Seve()
    {
        if (File.Exists(path) && System.Windows.MessageBox.Show(
            $"Zastąpić plik {path}? Zapis może usunąć metadane EXIF. Aby zachować oryginał, wybierz „Zapisz jako”.",
            "Zapisz obraz", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning,
            System.Windows.MessageBoxResult.No) != System.Windows.MessageBoxResult.Yes) return;
        SaveTo(path);
    }

    /// <summary>Zapisuje obraz i dopiero po powodzeniu aktualizuje ścieżkę i stan edytora.</summary>
    private void SaveTo(string filename)
    {
        try
        {
            if (destImage == null) return;
            SafeFiles.Save(destImage, filename);
            path = filename;
            IsSaved = true;
        }
        catch (Exception ex)
        {
            IsSaved = false;
            System.Windows.MessageBox.Show(ex.Message, "Nie udało się zapisać obrazu");
        }
    }

    /// <summary>Pozwala wybrać nową nazwę, katalog i format zapisu.</summary>
    [RelayCommand]
    private void SaveAs()
    {        
        Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();        
        dlg.RestoreDirectory = true;
        dlg.InitialDirectory = System.IO.Path.GetDirectoryName(path);
        dlg.FileName = System.IO.Path.GetFileNameWithoutExtension(path); 
        dlg.AddExtension = true;
        dlg.Title = "Zapisz obraz jako (metadane EXIF mogą zostać pominięte)";
        dlg.Filter = "JPG (.jpg)|*.jpg|PNG (.png)|*.png|JPEG (.jpeg)|*.jpeg";
        dlg.FilterIndex = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => 2, ".jpeg" => 3, _ => 1
        };
        dlg.OverwritePrompt = true;
        Nullable<bool> result = dlg.ShowDialog();        
        if (result == true)
        {
            SaveTo(dlg.FileName);
        }
    }

    /// <summary>Obraca obraz o 90 stopni w lewo.</summary>
    [RelayCommand]
    private void RotateLeft()
    {
        destImage = RotateImage(-90);
        Image = destImage;
    }

    /// <summary>Obraca obraz o 90 stopni w prawo.</summary>
    [RelayCommand]
    private void RotateRight()
    {       
        destImage = RotateImage(90);
        Image = destImage;
    }

    /// <summary>Tworzy obraz obrócony o zadany kąt w stopniach.</summary>
    private BitmapSource? RotateImage(double angle)
    {
         return TransformImage(true, angle, false);  
    }

    /// <summary>Tworzy odbicie obrazu w wybranym kierunku.</summary>
    private BitmapSource? FlipImage(bool horizontal)
    {
        return TransformImage(false, 0, horizontal); 
    }

    /// <summary>Stosuje obrót lub odbicie. W razie błędu zachowuje poprzedni obraz.</summary>
    private BitmapSource? TransformImage(bool action,double angle, bool horizontal)
    {
        try
        {
            TransformedBitmap transformBmp = new TransformedBitmap();
            transformBmp.BeginInit();
            if (destImage == null) return null;
            transformBmp.Source = destImage;
            if (action)
            {

                transformBmp.Transform = new RotateTransform(angle);
            }
            else
            {
                transformBmp.Transform = horizontal ? new ScaleTransform(-1, 1) : new ScaleTransform(1, -1);
            }
            transformBmp.EndInit();
            return (BitmapSource)transformBmp;            
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return destImage;
        }
    }

    /// <summary>Odbija obraz w poziomie.</summary>
    [RelayCommand]
    private void FlipHorizontal()
    {
        destImage = FlipImage(true);
        Image = destImage;
    }
    /// <summary>Odbija obraz w pionie.</summary>
    [RelayCommand]
    private void FlipVertical()
    {
        destImage = FlipImage(false);
        Image = destImage;
    }

    /// <summary>Zastępuje obraz roboczy wersją w odcieniach szarości.</summary>
    [RelayCommand]
    private void ToGrayScale()
    {
        destImage = TransformToGrayScale();
        Image = destImage;
    }

    /// <summary>Konwertuje piksele do formatu Gray32Float, o ile obraz jest dostępny.</summary>
    private BitmapSource? TransformToGrayScale()
    {
        if (destImage == null) return null;
        FormatConvertedBitmap newFormatedBitmapSource = new FormatConvertedBitmap();
        newFormatedBitmapSource.BeginInit();
        newFormatedBitmapSource.Source = destImage;
        newFormatedBitmapSource.DestinationFormat = PixelFormats.Gray32Float;
        //newFormatedBitmapSource.DestinationFormat = PixelFormats.
        newFormatedBitmapSource.EndInit();
        return (BitmapSource)newFormatedBitmapSource;
    }


    /// <summary>Polecenie kadrowania zarezerwowane do przyszłej implementacji.</summary>
    [RelayCommand]
    private void Crop()
    {
    }

    /// <summary>Polecenie zmiany rozmiaru zarezerwowane do przyszłej implementacji.</summary>
    [RelayCommand]
    private void Resize()
    {
    }


    #endregion metody

}
