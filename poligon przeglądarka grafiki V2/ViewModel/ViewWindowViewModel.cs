using CommunityToolkit.Mvvm.ComponentModel;
using poligon_pezeglądarka_grafiki.Model;
using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Udostępnia pełny obraz oraz nawigację w kolejności bieżącej galerii.</summary>
public sealed partial class ViewWindowViewModel : ObservableObject, IDisposable
{
    /// <summary>Źródło wspólnej kolejki stron i operacji na zdjęciach.</summary>
    private readonly MainWindowViewModel? owner;
    /// <summary>Ścieżki są potrzebne tylko po otwarciu pliku spoza programu.</summary>
    private readonly List<string> paths = [];
    /// <summary>Token galerii chroniący przed przejściem do innego katalogu po zmianie sesji.</summary>
    private readonly CancellationToken session;
    /// <summary>Tylko jeden obraz w pełnej rozdzielczości może być dekodowany jednocześnie.</summary>
    private readonly SemaphoreSlim decoder = new(1, 1);
    /// <summary>Numer ostatniego żądania, pozwalający pominąć nieaktualne wyniki.</summary>
    private int revision;
    /// <summary>Pozycja docelowa uwzględniająca szybkie powtórzenia klawiszy.</summary>
    private int requested;
    /// <summary>Blokuje zmiany widoku po zamknięciu okna.</summary>
    private bool closed;
    /// <summary>Odtwarzacz tylko dla bieżącego animowanego GIF-a.</summary>
    private GifPlayback? playback;
    private Services.FramePlayback? animation;
    private int page;
    [ObservableProperty] private bool multiplePages;
    [ObservableProperty] private string pageLabel = "";

    /// <summary>Zmienia stronę TIFF bez przechodzenia do sąsiedniego pliku.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task ChangePageAsync(string direction)
    {
        if (!MultiplePages || requested != Index || closed) return;
        PauseSlides();
        int number = page + (direction == "+" ? 1 : -1);
        if (number >= 0 && number < pageCount) await LoadAsync(Index, false, number);
    }
    private int pageCount;
    /// <summary>Obraz otwarty z pełnym odczytem danych, bez blokowania pliku.</summary>
    [ObservableProperty] private BitmapSource? image;
    /// <summary>Nazwa pliku i pozycja względem liczby zdjęć w całym katalogu.</summary>
    [ObservableProperty] private string caption = string.Empty;
    /// <summary>Komunikat o oczekiwaniu na plik lub błędzie dekodowania.</summary>
    [ObservableProperty] private string status = string.Empty;
    /// <summary>Indeks zdjęcia do zaznaczenia po powrocie do galerii.</summary>
    internal int Index { get; private set; }
    /// <summary>Ścieżka odpowiadająca obrazowi wyświetlanemu w oknie.</summary>
    /// <summary>Ścieżka obrazu wyświetlanego w panelu właściwości.</summary>
    public string? CurrentPath { get; private set; }
    /// <summary>Wskazuje, czy podgląd działa bez okna galerii.</summary>
    internal bool Standalone => owner == null;
    /// <summary>Liczba dostępnych pozycji, także jeszcze niewczytanych.</summary>
    private int Total => owner == null ? paths.Count : Math.Max(owner.FilesToLoad, owner.Photos.Count);

    /// <summary>Otwiera zdjęcie z galerii bez ponownego skanowania i sortowania katalogu.</summary>
    internal ViewWindowViewModel(MainWindowViewModel owner, int index)
    {
        this.owner = owner;
        session = owner.Photos[index].Ctoken;
        Index = requested = index;
    }

    /// <summary>Odtwarza listę do nawigacji po bezpośrednim otwarciu pliku w systemie.</summary>
    public ViewWindowViewModel(string path)
    {
        string full = Path.GetFullPath(path);
        string? folder = Path.GetDirectoryName(full);
        var settings = BrokerIni.GetBroker();
        var filter = settings.Filter;
        if (folder != null && filter.AllowsFolder(folder) && filter.AllowsFile(full))
        {
            try
            {
                var files = new DirectoryInfo(folder).EnumerateFiles().Where(f => filter.AllowsFile(f.FullName)).ToList();
                paths.AddRange(BrokerFile.SortGallery(files, settings.Sortowaniekryterium, settings.Sortowaniekierunek,
                    CancellationToken.None).Select(f => f.FullName));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { paths.Clear(); }
        }
        Index = paths.FindIndex(p => p.Equals(full, StringComparison.OrdinalIgnoreCase));
        if (Index < 0)
        {
            paths.Clear();
            paths.Add(full);
            Index = 0;
        }
        requested = Index;
    }

    /// <summary>Pokazuje bieżące zdjęcie lub przesuwa wybór o podaną liczbę pozycji.</summary>
    internal async Task MoveAsync(int step)
    {
        PauseSlides();
        if (closed || session.IsCancellationRequested || Total == 0) return;
        int target = Math.Clamp(requested + step, 0, Total - 1);
        if (step != 0 && target == requested) return;
        requested = target;
        await LoadAsync(target, false);
    }

    /// <summary>Pokaz zachowuje ostatni prawidłowy obraz aż do udanego odczytu następnego.</summary>
    private async Task LoadAsync(int target, bool slide, int number = 0)
    {
        int version = ++revision;
        if (!slide) Status = Txt.Get("UI.Loading");
        if (owner != null)
        {
            while (target >= owner.Photos.Count && owner.Lock != Marker.End)
            {
                int before = owner.Photos.Count;
                await owner.LoadPartFileList();
                if (version != revision || session.IsCancellationRequested) return;
                if (owner.Photos.Count == before) break;
            }
            if (target >= owner.Photos.Count)
            {
                requested = Index;
                Status = Txt.Get("Message.CouldNotLoadTheNextPage");
                return;
            }
            // Używamy tej samej blokady i zadania co panel miniatur.
            if (owner.Lock == Marker.Unlock && (target + 1) * 4 >= owner.Photos.Count * 3)
                _ = owner.LoadPartFileList();
        }

        string path = owner == null ? paths[target] : owner.Photos[target].Path;
        await decoder.WaitAsync();
        try
        {
            if (version != revision || session.IsCancellationRequested) return;
            BitmapSource? bitmap = null;
            bool autoRotate = BrokerIni.GetBroker().AutoRotateExif;
            GifPlayback? next = null;
            Services.FramePlayback? frames = null;
            int pages = 1;
            try
            {
                bitmap = await Task.Run(() =>
                {
                    using var stream = File.OpenRead(path);
                    string kind = Services.ImageReader.Identify(stream, path);
                    if (kind == ".gif") next = GifPlayback.Open(path);
                    if (kind == ".webp") frames = Services.ImageReader.WebP(stream);
                    if (kind == ".png") frames = Services.PngAnimation.Open(stream);
                    return next == null && frames == null ? Decode(path, autoRotate, number, out pages) : null;
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                NotSupportedException or ArgumentException or FormatException or InvalidOperationException or
                System.Runtime.InteropServices.COMException or OverflowException or InvalidDataException)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
            if (version != revision || session.IsCancellationRequested)
            {
                next?.Dispose();
                frames?.Dispose();
                return;
            }
            if (next != null) bitmap = next.Start();
            if (frames != null) bitmap = frames.Start();
            if (slide && bitmap == null) return;
            playback?.Dispose();
            playback = next;
            animation?.Dispose();
            animation = frames;
            pageCount = pages;
            page = number;
            MultiplePages = pages > 1 && bitmap != null;
            PageLabel = $"{number + 1} / {pages}";
            requested = Index = target;
            CurrentPath = path;
            OnPropertyChanged(nameof(CurrentPath));
            Caption = $"{target + 1} / {Total}     ·     {Path.GetFileName(path)}";
            Image = bitmap;
            Status = bitmap == null ? Txt.Get("Message.CannotReadImageUseTheArrow") : string.Empty;
        }
        finally { decoder.Release(); }
    }

    /// <summary>Wczytuje piksele poza wątkiem interfejsu i zwalnia uchwyt przed wyświetleniem.</summary>
    internal static BitmapSource Decode(string path, bool autoRotate) => Decode(path, autoRotate, 0, out _);

    private static BitmapSource Decode(string path, bool autoRotate, int number, out int pages)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        int orientation = autoRotate ? ExifBlock.Preview(stream, out _)?.Orientation ?? 1 : 1;
        var bitmap = Services.ImageReader.Read(stream, path, out pages, number);
        var result = Services.ImageEdits.Orient(bitmap, orientation);
        result.Freeze();
        return result;
    }

    /// <summary>Przenosi widoczne zdjęcie do Kosza. Zwraca fałsz, gdy okno należy zamknąć.</summary>
    internal async Task<bool> DeleteAsync()
    {
        PauseSlides();
        if (closed || session.IsCancellationRequested || CurrentPath == null || Image == null ||
            requested != Index || Status.Length != 0) return true;
        if (owner != null)
        {
            if (Index >= owner.Photos.Count || owner.Photos[Index].Path != CurrentPath) return true;
            var photo = owner.Photos[Index];
            owner.Files.DeleteFile([photo]);
            if (owner.Photos.Contains(photo)) return true;
        }
        else
        {
            if (paths[Index] != CurrentPath || !BrokerFile.DeleteFile(CurrentPath)) return true;
            try
            {
                string libraryPath = (System.Windows.Application.Current as App)?.LibraryPath ?? PhotoLibrary.DefaultPath;
                new PhotoLibrary(libraryPath).Relocate([(CurrentPath, null)]);
            }
            catch (Exception ex)
            {
                new Services.DialogService().Show(new(Txt.Get("Message.LibraryUpdateFailed"), ex.Message, error: true));
            }
            paths.RemoveAt(Index);
        }
        if (Total == 0 || session.IsCancellationRequested) return false;
        CurrentPath = null;
        requested = Math.Min(Index, Total - 1);
        await MoveAsync(0);
        return true;
    }

    /// <summary>Odrzuca spóźnione wyniki bez anulowania kolejki nadal używanej przez galerię.</summary>
    public void Dispose()
    {
        closed = true;
        playback?.Dispose();
        playback = null;
        animation?.Dispose();
        animation = null;
        PauseSlides();
        revision++;
        Image = null;
    }
}
