

using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.VisualBasic;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
//using NetVips;


namespace poligon_pezeglądarka_grafiki.Model;

public partial class Photo : ObservableObject, IDisposable
{
    /*jak by to działało jak bym zrobił do tego helpera?
     * - przeniesć tam wszystkie metody
     * zintegrować Ohoto Z FilesIO
     * - uzupełnić o brakujące pola
     * -uzupełnić helper o brakujące metody
     */
    public string Path { get; set; }

    [ObservableProperty]
    private string _Name;// powinno być bez rozszeżenia skoro osobno jest Extension ??

    [ObservableProperty]
    private ImageSource image;

    [ObservableProperty]
    private bool isSelected = false;
    //from filesIO
    public string Extension { get; set; } = string.Empty;
    public ImageSource Icon { get; set; }
    public long Size { get; set; }//tu dać normalną wartość
    //public long RealSize { get; set; }// a tu zostawiamy long do obliczeń
    public CancellationToken Ctoken { get; set; }

    public DateTime DateModified { get; set; }
    public override string ToString() => Path;
        
    //public ExifMetadata Metadata { get; } tu trzeba zbudować właśną klasę do odczytu metadanych
    // test jest po to żeby załadować w odpowiedniej kolejności pliki ale bez grafiki
    // żeby nie było opóźnień a samą grafikę przerobić w osobnym wątku jak się da
    // i do tego służy metoda publiczna

    // exif mogą też przechowywać orientację zdjęcia/obrazu, warto ją odczytać
    // tak samo jak i komentarz z PNG (png trzeba samemu rozkodować)

    public string maska = string.Empty;
    //czy to jest potrzebne??
    private bool disposedValue = false;

    public Photo(string path)
    {
        Path = path;
        //_streamSource = new FileStream(path, FileMode.Open, FileAccess.Read);
        //_source = new Uri(path);       
        Name = System.IO.Path.GetFileName(path);
        Image = PhotoHelper.CreateEmtpyBitmapSource();
        Extension = System.IO.Path.GetExtension(path);
    }
    
    private static readonly SemaphoreSlim DecodeSlots = new(4);
    private int loadVersion;
    internal ThumbnailCache? Cache { get; set; }
    internal bool WasEvicted { get; set; }
    internal double ThumbnailAspect { get; private set; } = 1;

    public Task Load(CancellationToken token = default) => DecodeAsync(token, false);
    internal Task RestoreAsync() => DecodeAsync(Ctoken, true);

    private async Task DecodeAsync(CancellationToken token, bool restoring)
    {
        if (token == default) token = Ctoken;
        string path = Path;
        int version = ++loadVersion;
        try
        {
            await DecodeSlots.WaitAsync(token);
            BitmapImage thumbnail;
            try
            {
                if (restoring && Cache?.IsVisible(this) != true)
                {
                    WasEvicted = true;
                    return;
                }
                thumbnail = await Task.Run(() =>
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                        FileShare.Read | FileShare.Delete);
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.DecodePixelHeight = 200;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return bitmap;
                }, token);
            }
            finally
            {
                DecodeSlots.Release();
            }

            if (token.IsCancellationRequested || version != loadVersion || Path != path) return;
            ThumbnailAspect = thumbnail.Width / thumbnail.Height;
            WasEvicted = false;
            if (Cache != null) Cache.Store(this, thumbnail);
            else Image = thumbnail;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or FormatException or
            System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            // Uszkodzony lub usunięty plik nie przerywa ładowania pozostałych miniatur.
            Debug.WriteLine($"Miniatura {path}: {ex.Message}");
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposedValue)
        {
            if (disposing)
            {
                // TODO: Wyczyścić stan zarządzany (obiekty zarządzane)
                Name = string.Empty;
                Path = string.Empty;
                Extension = string.Empty;
                Size = 0;
                Ctoken = default(CancellationToken);
                DateModified = default(DateTime);
                maska = string.Empty;
            }

            // TODO: Zwolnić niezarządzane zasoby (niezarządzane obiekty) i przesłonić finalizator
            // TODO: Ustawić wartość null dla dużych pól
            Image = null;
            Icon = null;
            disposedValue = true;
        }
    }

    // // TODO: Przesłonić finalizator tylko w sytuacji, gdy powyższa metoda „Dispose(bool disposing)” zawiera kod służący do zwalniania niezarządzanych zasobów
    // ~Photo()
    // {
    //     // Nie zmieniaj tego kodu. Umieść kod czyszczący w metodzie „Dispose(bool disposing)”.
    //     Dispose(disposing: false);
    // }

    public void Dispose()
    {
        // Nie zmieniaj tego kodu. Umieść kod czyszczący w metodzie „Dispose(bool disposing)”.        
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
