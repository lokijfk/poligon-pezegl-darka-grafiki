using poligon_pezeglądarka_grafiki.Services;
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

/// <summary>Reprezentuje zdjęcie oraz stan jego miniatury w galerii.</summary>
public partial class Photo : ObservableObject, IDisposable
{
    /*jak by to działało jak bym zrobił do tego helpera?
     * - przeniesć tam wszystkie metody
     * zintegrować Ohoto Z FilesIO
     * - uzupełnić o brakujące pola
     * -uzupełnić helper o brakujące metody
     */
    /// <summary>Ścieżka źródłowego pliku obrazu.</summary>
    [ObservableProperty] private string path = string.Empty;

    /// <summary>Nazwa pliku z rozszerzeniem.</summary>
    [ObservableProperty]
    private string _Name;// powinno być bez rozszeżenia skoro osobno jest Extension ??

    /// <summary>Miniatura lub grafika zastępcza, zwalniana przy usuwaniu obiektu.</summary>
    [ObservableProperty]
    private ImageSource? image;

    /// <summary>Stan zaznaczenia zdjęcia w widoku.</summary>
    [ObservableProperty]
    private bool isSelected = false;
    //from filesIO
    /// <summary>Rozszerzenie wraz z kropką.</summary>
    public string Extension { get; set; } = string.Empty;
    /// <summary>Ikona skojarzona ze zdjęciem.</summary>
    public ImageSource? Icon { get; set; }
    /// <summary>Rozmiar pliku w bajtach.</summary>
    public long Size { get; set; }//tu dać normalną wartość
    //public long RealSize { get; set; }// a tu zostawiamy long do obliczeń
    /// <summary>Token anulowania sesji galerii.</summary>
    public CancellationToken Ctoken { get; set; }

    /// <summary>Czas ostatniej modyfikacji pliku.</summary>
    public DateTime DateModified { get; set; }
    /// <summary>Zwraca ścieżkę zdjęcia.</summary>
    public override string ToString() => Path;
        
    //public ExifMetadata Metadata { get; } tu trzeba zbudować właśną klasę do odczytu metadanych
    // test jest po to żeby załadować w odpowiedniej kolejności pliki ale bez grafiki
    // żeby nie było opóźnień a samą grafikę przerobić w osobnym wątku jak się da
    // i do tego służy metoda publiczna

    // exif mogą też przechowywać orientację zdjęcia/obrazu, warto ją odczytać
    // tak samo jak i komentarz z PNG (png trzeba samemu rozkodować)

    /// <summary>Ścieżka obrazu zastępczego.</summary>
    public string maska = string.Empty;
    //czy to jest potrzebne??
    /// <summary>Chroni przed ponownym zwalnianiem zasobów.</summary>
    private bool disposedValue = false;

    /// <summary>Pobiera nazwę i rozszerzenie ze ścieżki bez dekodowania pliku.</summary>
    public Photo(string path)
    {
        Path = path;
        //_streamSource = new FileStream(path, FileMode.Open, FileAccess.Read);
        //_source = new Uri(path);       
        Name = System.IO.Path.GetFileName(path);
        Image = Placeholder;
        Extension = System.IO.Path.GetExtension(path);
    }
    
    /// <summary>Numer odczytu zabezpieczający przed nadpisaniem nowszej miniatury starszym wynikiem.</summary>
    /// <summary>Krótki opis przypisań w bibliotece wyświetlany na miniaturze.</summary>
    [ObservableProperty] private string libraryBadge = "";

    /// <summary>Numer grupy identycznych plików. Zero oznacza zwykły wynik.</summary>
    public int DuplicateGroup { get; init; }

    /// <summary>Oznaczenie wzorca lub procent dopasowania w wynikach wyszukiwania wizualnego.</summary>
    public string SimilarityBadge { get; init; } = "";

    /// <summary>Informuje, że plik zawiera rozpoznany blok EXIF.</summary>
    [ObservableProperty] private bool hasExif;

    /// <summary>Opcja obowiązująca również po ponownym wczytaniu miniatury z dysku.</summary>
    internal bool AutoRotateExif { get; init; } = true;

    private int loadVersion;
    /// <summary>Pamięć miniatur przypisana do sesji zdjęcia.</summary>
    internal ThumbnailCache? Cache { get; set; }

    /// <summary>Jedna przezroczysta bitmapa dla wszystkich oczekujących zdjęć, również na innych wątkach.</summary>
    private static readonly BitmapSource Placeholder = CreatePlaceholder();

    private static BitmapSource CreatePlaceholder()
    {
        var image = PhotoHelper.CreateEmtpyBitmapSource();
        image.Freeze();
        return image;
    }
    /// <summary>Informuje, że miniaturę usunięto z pamięci i można ją odtworzyć.</summary>
    internal bool WasEvicted { get; set; }
    /// <summary>Stosunek szerokości do wysokości zachowany po zwolnieniu miniatury.</summary>
    internal double ThumbnailAspect { get; private set; } = 1;

    /// <summary>Rozpoczyna dekodowanie miniatury dla galerii.</summary>
    public Task Load(CancellationToken token = default) => DecodeAsync(token, false);

    /// <summary>Przy zapisie przez inny program czeka na zwolnienie blokady pliku.</summary>
    internal async Task LoadAfterWriteAsync(CancellationToken token)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                await DecodeAsync(token, false, attempt < 5);
                return;
            }
            catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
            {
                await Task.Delay(100 << attempt, token);
            }
        }
    }
    /// <summary>Ponownie dekoduje zwolnioną miniaturę, o ile zdjęcie jest nadal widoczne.</summary>
    internal Task RestoreAsync() => DecodeAsync(Ctoken, true);

    /// <summary>Sprawdza aktualność wyniku przed przypisaniem obrazu i jego proporcji.</summary>
    /// <param name="token">Token anulowania bieżącej operacji.</param>
    /// <param name="restoring">Określa, czy pomijać niewidoczne zdjęcia przy odtwarzaniu z pamięci podręcznej.</param>
    /// <param name="retryLocked">Przekazuje błąd blokady do mechanizmu ponowień.</param>
    private async Task DecodeAsync(CancellationToken token, bool restoring, bool retryLocked = false)
    {
        if (token == default) token = Ctoken;
        string path = Path;
        int version = ++loadVersion;
        try
        {
            var result = await ThumbnailService.DecodeAsync(path, AutoRotateExif, token,
                restoring ? () => Cache?.IsVisible(this) == true : null);
            if (result == null)
            {
                WasEvicted = true;
                return;
            }

            if (token.IsCancellationRequested || version != loadVersion || Path != path) return;
            var thumbnail = result.Value.Image;
            HasExif = result.Value.HasExif;
            ThumbnailAspect = thumbnail.Width / thumbnail.Height;
            WasEvicted = false;
            if (Cache != null) Cache.Store(this, thumbnail);
            else Image = thumbnail;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (IOException ex) when (retryLocked && (ex.HResult & 0xffff) is 32 or 33) { throw; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or FormatException or
            System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            // Uszkodzony lub usunięty plik nie przerywa ładowania pozostałych miniatur.
            Debug.WriteLine($"Miniatura {path}: {ex.Message}");
        }
    }

    /// <summary>Zwalnia odwołania do grafiki przy jawnym usuwaniu obiektu.</summary>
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

    /// <summary>Kończy korzystanie z zasobów zdjęcia.</summary>
    public void Dispose()
    {
        // Nie zmieniaj tego kodu. Umieść kod czyszczący w metodzie „Dispose(bool disposing)”.        
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
