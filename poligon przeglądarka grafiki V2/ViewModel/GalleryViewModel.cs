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

internal sealed record GalleryRequest(string Folder, string Sort, string Direction, string[] Extensions, bool Paged);

public sealed partial class GalleryViewModel : ObservableObject
{
    private readonly ImageSource icon = PhotoHelper.CreateEmtpyBitmapSource();
    private readonly ImageSource placeholder = new BitmapImage(new Uri("pack://application:,,,/img/g1.png"));
    private CancellationTokenSource? cts;
    public ObservableCollection<Photo> Photos { get; } = [];

    [ObservableProperty] private int filesToLoad;
    [ObservableProperty] private int fileLoaded;
    [ObservableProperty] private string selectedTreeItem = string.Empty;

    private const int PageSize = 100;
    internal ThumbnailCache? Thumbnails { get; private set; }
    private FileInfo[] galleryFiles = [];
    private int nextFile;
    private int requestedEnd;
    private Task galleryTask = Task.CompletedTask;
    private Marker _lock = Marker.End;
    public Marker Lock
    {
        get => _lock;
        private set => SetProperty(ref _lock, value);
    }

    internal void UpdateCount(int count)
    {
        FilesToLoad = count;
        FileLoaded = Math.Min(Photos.Count, count);
    }

    internal bool AddPhoto(string path)
    {
        if (string.IsNullOrEmpty(path) || cts == null || cts.IsCancellationRequested) return false;
        var photo = new Photo(path) { Cache = Thumbnails, Ctoken = cts.Token, Image = placeholder };
        Photos.Add(photo);
        _ = photo.Load(cts.Token);
        return true;
    }

    internal void Cancel()
    {
        var old = cts;
        cts = null;
        if (old == null) return;
        old.Cancel();
        Thumbnails?.Clear();
        Thumbnails = null;
        _ = DisposeAfterLoadAsync(old, galleryTask);
    }

    private static async Task DisposeAfterLoadAsync(CancellationTokenSource source, Task load)
    {
        try { await load; }
        finally { source.Dispose(); }
    }

    internal void Start(GalleryRequest? request, TreeModel? selected)
    {
        Cancel();
        Lock = Marker.End;
        nextFile = requestedEnd = FileLoaded = FilesToLoad = 0;
        galleryFiles = [];
        Photos.Clear();
        if (request == null) return;

        SelectedTreeItem = request.Folder;
        if (request.Paged) Thumbnails = new ThumbnailCache(placeholder);
        cts = new CancellationTokenSource();
        Lock = Marker.Lock;
        galleryTask = LoadGalleryAsync(cts.Token, request, selected);
    }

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

    private async Task LoadGalleryAsync(CancellationToken token, GalleryRequest? request = null, TreeModel? selected = null)
    {
        try
        {
            if (request != null)
            {
                var files = await BrokerFile.ReadGalleryAsync(request.Folder, request.Sort,
                    request.Direction, request.Extensions, token);
                token.ThrowIfCancellationRequested();
                galleryFiles = files;
                FilesToLoad = files.Length;
                if (selected?.Path == request.Folder) selected.CountFiles = files.Length;
                // Tylko standardowa galeria zgłasza żądania następnej strony.
                requestedEnd = request.Paged ? Math.Min(PageSize, files.Length) : files.Length;
            }

            while (nextFile < requestedEnd)
            {
                token.ThrowIfCancellationRequested();
                int end = Math.Min(nextFile + PageSize, requestedEnd);
                var page = new List<Photo>(end - nextFile);
                while (nextFile < end)
                {
                    var file = galleryFiles[nextFile++];
                    var photo = new Photo(file.FullName)
                    {
                        Size = file.Length, DateModified = file.LastWriteTime,
                        Icon = icon, Image = placeholder, IsSelected = nextFile == 1,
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
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
                Debug.WriteLine($"Ładowanie galerii {SelectedTreeItem}: {ex}");
        }
        finally
        {
            if (!token.IsCancellationRequested)
                Lock = nextFile < galleryFiles.Length ? Marker.Unlock : Marker.End;
        }
    }
}
