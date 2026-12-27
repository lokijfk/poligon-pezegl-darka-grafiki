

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

public partial class EditWindowViewModel : ObservableObject
{
    // zmiana podejścia
    // osobno obraz do edycji i jego kopia jako obraz wyświetlany
    // ten do edycji ma być zapisywany i z niego są brane dane do zmiany rozmiaru
    public string WindowTitle => $"Edytor - {System.IO.Path.GetFileName(path)}";
    //[ObservableProperty]
    //private BitmapImage myBitmapImage = new();
    /// <summary>
    /// obraz publiczny
    /// </summary>
    [ObservableProperty]
    private ImageSource? _Image;

    /// <summary>
    /// obraz roboczy
    /// </summary>
    private BitmapSource? destImage;
    [ObservableProperty]
    double myWidth;
    [ObservableProperty]
    double myHeight;

    [ObservableProperty]
    private bool isSaved = false;
    private string path = string.Empty;

    #region konstruktory

    public EditWindowViewModel(string path)
    {
        if ((path != null) && (File.Exists(path)))
        {
            this.path = path;
            LoadImageX(path);
        }
        
    }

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

    [RelayCommand]
    private void Seve()
    {
        if (File.Exists(path) && System.Windows.MessageBox.Show(
            $"Zastąpić plik {path}? Zapis może usunąć metadane EXIF. Aby zachować oryginał, wybierz „Zapisz jako”.",
            "Zapisz obraz", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning,
            System.Windows.MessageBoxResult.No) != System.Windows.MessageBoxResult.Yes) return;
        SaveTo(path);
    }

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

    [RelayCommand]
    private void RotateLeft()
    {
        destImage = RotateImage(-90);
        Image = destImage;
    }

    [RelayCommand]
    private void RotateRight()
    {       
        destImage = RotateImage(90);
        Image = destImage;
    }

    private BitmapSource? RotateImage(double angle)
    {
         return TransformImage(true, angle, false);  
    }

    private BitmapSource? FlipImage(bool horizontal)
    {
        return TransformImage(false, 0, horizontal); 
    }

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

    [RelayCommand]
    private void FlipHorizontal()
    {
        destImage = FlipImage(true);
        Image = destImage;
    }
    [RelayCommand]
    private void FlipVertical()
    {
        destImage = FlipImage(false);
        Image = destImage;
    }

    [RelayCommand]
    private void ToGrayScale()
    {
        destImage = TransformToGrayScale();
        Image = destImage;
    }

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


    [RelayCommand]
    private void Crop()
    {
    }

    [RelayCommand]
    private void Resize()
    {
    }


    #endregion metody

}
