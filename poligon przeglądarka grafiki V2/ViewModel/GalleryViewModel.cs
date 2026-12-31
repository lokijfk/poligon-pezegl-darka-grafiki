using poligon_pezeglądarka_grafiki.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using poligon_pezeglądarka_grafiki.Model;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Parametry odczytu katalogu ustalone przed rozpoczęciem ładowania.</summary>
/// <param name="Folder">Ścieżka katalogu źródłowego.</param>
/// <param name="Sort">Kryterium sortowania zdjęć.</param>
/// <param name="Direction">Kierunek sortowania zdjęć.</param>
/// <param name="Filter">Reguły widoczności katalogów i zdjęć.</param>
/// <param name="Paged">Określa, czy po pierwszej stronie czekać na żądania widoku.</param>
internal sealed record GalleryRequest(string Folder, string Sort, string Direction, BrowsingFilter Filter, bool Paged);

/// <summary>Stan listy sprzed odświeżenia po transferze, także poza pierwszą stroną.</summary>
internal sealed record GalleryPosition(int Loaded, HashSet<string> Selected, string? Anchor, Action Restore, int VisibleCount = 0);

/// <summary>Zarządza asynchronicznym ładowaniem stron zdjęć i pamięcią miniatur.</summary>
public sealed partial class GalleryViewModel : ObservableObject
{
    /// <summary>Pusta ikona przypisywana nowym zdjęciom.</summary>
    private readonly ImageSource icon = PhotoHelper.CreateEmtpyBitmapSource();
    /// <summary>Obraz zastępczy używany przed dekodowaniem i po zwolnieniu miniatury.</summary>
    private readonly Lazy<ImageSource> placeholder = new(() => new BitmapImage(new Uri("pack://application:,,,/img/g1.png")));
    /// <summary>Źródło anulowania bieżącej sesji galerii.</summary>
    private CancellationTokenSource? cts;
    /// <summary>Zdjęcia udostępnione widokowi po przygotowaniu miniatur.</summary>
    public ObservableCollection<Photo> Photos { get; } = [];

    /// <summary>Łączna liczba plików spełniających filtr.</summary>
    [ObservableProperty] private int filesToLoad;
    /// <summary>Liczba przetworzonych plików pokazywana na pasku postępu.</summary>
    [ObservableProperty] private int fileLoaded;
    /// <summary>Ścieżka katalogu używana przez bieżącą sesję.</summary>
    [ObservableProperty] private string selectedTreeItem = string.Empty;

    /// <summary>Maksymalna liczba zdjęć przygotowywanych na jednej stronie.</summary>
    private const int PageSize = 100;
    /// <summary>Pamięć miniatur aktywnej galerii stronicowanej.</summary>
    internal ThumbnailCache? Thumbnails { get; private set; }
    /// <summary>Posortowany wykaz plików z chwili otwarcia katalogu.</summary>
    /// <summary>Aktualne zaznaczenie do pokazania ścieżki w stopce.</summary>
    [ObservableProperty] private Photo? selectedPhoto;
    /// <summary>Informacja o liczbie dopasowań i pominiętych elementach.</summary>
    [ObservableProperty] private string searchStatus = "";
    /// <summary>Sygnalizuje wyszukiwanie plików do chwili ustalenia listy wyników.</summary>
    [ObservableProperty] private bool isSearching;
    private SearchResult? results;
    internal LibraryViewModel? Library { get; set; }
    internal bool IsFiltered { get; private set; }
    internal bool RestoringPosition { get; private set; }

    private FileInfo[] galleryFiles = [];
    /// <summary>Indeks pierwszego pliku oczekującego na przetworzenie.</summary>
    private int nextFile;
    /// <summary>Indeks za ostatnim zdjęciem, które widok zlecił do wczytania.</summary>
    private int requestedEnd;
    /// <summary>Zadanie współdzielone przez równoczesne żądania ładowania.</summary>
    private Task galleryTask = Task.CompletedTask;
    /// <summary>Stan ładowania ostatnio przekazany widokowi.</summary>
    private Marker _lock = Marker.End;
    /// <summary>Informuje, czy trwa ładowanie i czy pozostały kolejne strony.</summary>
    public Marker Lock
    {
        get => _lock;
        private set => SetProperty(ref _lock, value);
    }

    /// <summary>Uzgadnia licznik galerii z liczbą plików pozostałych na dysku.</summary>
    internal void UpdateCount(int count)
    {
        FilesToLoad = count;
        FileLoaded = Math.Min(Photos.Count, count);
    }

    /// <summary>Anuluje sesję i usuwa odwołania do jej miniatur.</summary>
    internal void Cancel()
    {
        IsSearching = false;
        var old = cts;
        cts = null;
        if (old == null) return;
        old.Cancel();
        Thumbnails?.Clear();
        Thumbnails = null;
        _ = DisposeAfterLoadAsync(old, galleryTask);
    }

    /// <summary>Zwalnia źródło tokenów po zakończeniu korzystającego z niego zadania.</summary>
    private static async Task DisposeAfterLoadAsync(CancellationTokenSource source, Task load)
    {
        try { await load; }
        finally { source.Dispose(); }
    }

    /// <summary>Kończy poprzednią sesję, resetuje liczniki i opcjonalnie rozpoczyna nowy odczyt.</summary>
    /// <param name="request">Parametry odczytu lub <see langword="null"/> w celu wyczyszczenia galerii.</param>
    /// <param name="selected">Węzeł do aktualizacji licznika plików.</param>
    /// <param name="query">Opcjonalne kryteria tymczasowego filtrowania.</param>
    internal void Start(GalleryRequest? request, TreeModel? selected, SearchCriteria? query = null,
        GalleryPosition? position = null)
    {
        Cancel();
        RestoringPosition = position != null;
        SelectedPhoto = null;
        results = null;
        IsFiltered = request != null && (query != null || Library?.Active == true);
        IsSearching = IsFiltered;
        SearchStatus = IsFiltered ? Txt.Get("Message.Searching") : "";
        Lock = Marker.End;
        nextFile = requestedEnd = FileLoaded = FilesToLoad = 0;
        galleryFiles = [];
        Photos.Clear();
        SelectedTreeItem = request?.Folder ?? string.Empty;
        if (request == null) return;

        if (request.Paged) Thumbnails = new ThumbnailCache(placeholder.Value);
        cts = new CancellationTokenSource();
        Lock = Marker.Lock;
        galleryTask = LoadGalleryAsync(cts.Token, request, selected, query, position);
    }

    /// <summary>Zleca następną stronę lub dołącza do trwającego ładowania.</summary>
    /// <param name="fullsize">Wartość <see langword="true"/> zleca wczytanie całej pozostałej listy.</param>
    /// <returns>Stan galerii po zakończeniu bieżącego zadania.</returns>
    public async Task<Marker> LoadPartFileList(bool fullsize = false)
    {
        if (cts == null || cts.IsCancellationRequested)
            return Lock;

        // Ponowne żądanie w trakcie ładowania czeka na tę samą stronę.
        if (fullsize) requestedEnd = galleryFiles.Length;
        if (Lock == Marker.Unlock && nextFile < galleryFiles.Length)
        {
            if (!fullsize) requestedEnd = Math.Min(nextFile + PageSize, galleryFiles.Length);
            Lock = Marker.Lock;
            galleryTask = LoadGalleryAsync(cts.Token);
        }
        await galleryTask;
        return Lock;
    }

    /// <summary>Odczytuje listę plików i publikuje całe strony po ustaleniu proporcji miniatur.</summary>
    private async Task LoadGalleryAsync(CancellationToken token, GalleryRequest? request = null, TreeModel? selected = null,
        SearchCriteria? query = null, GalleryPosition? position = null)
    {
        try
        {
            if (request != null)
            {
                var paths = Library?.Paths;
                bool orient = BrokerIni.GetBroker().AutoRotateExif;
                var progress = query?.Similar == null ? null : new Progress<(int Done, int Total)>(p =>
                {
                    if (!token.IsCancellationRequested && IsSearching)
                        SearchStatus = Txt.Get("Message.ComparisonProgress", p.Done, p.Total);
                });
                var found = query == null && paths == null ? null : await Task.Run(() => PhotoSearch.Find(request.Folder,
                    request.Filter, query ?? new SearchCriteria(), request.Sort, request.Direction, token, paths, orient, progress), token);
                var files = found?.Files ?? await BrokerFile.ReadGalleryAsync(request.Folder, request.Sort,
                    request.Direction, request.Filter, token);
                token.ThrowIfCancellationRequested();
                results = found;
                IsSearching = false;
                galleryFiles = files;
                FilesToLoad = files.Length;
                if (found != null) SearchStatus = (found.Scores == null ? Txt.Get("Message.Results0", files.Length) : Txt.Get("Message.Similar0", found.Scores.Count)) +
                    (found.Skipped > 0 ? Txt.Get("Message.Skipped0", found.Skipped) : "");
                else if (selected?.Path == request.Folder) selected.CountFiles = files.Length;
                // Tylko standardowa galeria zgłasza żądania następnej strony.
                requestedEnd = request.Paged ? Math.Min(PageSize, files.Length) : files.Length;
                if (position != null && request.Paged)
                {
                    int anchor = Array.FindIndex(files, f => string.Equals(f.FullName, position.Anchor, StringComparison.OrdinalIgnoreCase));
                    int selectedEnd = Array.FindLastIndex(files, f => position.Selected.Contains(f.FullName)) + 1;
                    int end = Math.Max(selectedEnd, anchor < 0 ? 0 : anchor + Math.Max(1, position.VisibleCount));
                    if (position.VisibleCount > 0) end = (end + PageSize - 1) / PageSize * PageSize;
                    requestedEnd = Math.Min(files.Length, Math.Max(requestedEnd, Math.Max(position.Loaded, end)));
                }
            }

            while (nextFile < requestedEnd)
            {
                token.ThrowIfCancellationRequested();
                bool autoRotate = BrokerIni.GetBroker().AutoRotateExif;
                int end = Math.Min(nextFile + PageSize, requestedEnd);
                var page = new List<Photo>(end - nextFile);
                while (nextFile < end)
                {
                    var file = galleryFiles[nextFile++];
                    var photo = new Photo(file.FullName)
                    {
                        LibraryBadge = Library?.Badge(file.FullName) ?? "",
                        DuplicateGroup = results?.Groups.GetValueOrDefault(file.FullName) ?? 0,
                        SimilarityBadge = results?.SimilarityBadge(file.FullName) ?? "",
                        AutoRotateExif = autoRotate,
                        Size = file.Length, DateModified = file.LastWriteTime,
                        Icon = icon, Image = placeholder.Value, IsSelected = position?.Selected.Contains(file.FullName) ?? (nextFile == 1),
                        Ctoken = token, Cache = Thumbnails
                    };
                    page.Add(photo);
                }

                // Panel wylicza szerokości także niewidocznych zdjęć. Udostępniaj
                // całą stronę dopiero wtedy, kiedy znane są proporcje miniatur.
                foreach (var group in page.Chunk(ThumbnailService.Parallelism))
                {
                    token.ThrowIfCancellationRequested();
                    await Task.WhenAll(group.Select(photo => photo.Load(token)));
                    token.ThrowIfCancellationRequested();
                    FileLoaded = Math.Min(FilesToLoad, FileLoaded + group.Length);
                }
                foreach (var photo in page) Photos.Add(photo);
                await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
            }
            if (!token.IsCancellationRequested) position?.Restore();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
            {
                IsSearching = false;
                if (IsFiltered) SearchStatus = Txt.Get("Message.SearchError") + ex.Message;
                Debug.WriteLine($"Ładowanie galerii {SelectedTreeItem}: {ex}");
            }
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                RestoringPosition = false;
                Lock = nextFile < galleryFiles.Length ? Marker.Unlock : Marker.End;
            }
        }
    }
}
