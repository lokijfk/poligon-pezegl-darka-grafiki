using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.Control;
using poligon_pezeglądarka_grafiki.View.ext;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;
/// <summary>Łączy modele okna, drzewa, galerii i ustawień oraz przełącza widoki.</summary>
public partial class MainWindowViewModel : ObservableObject
{
    /// <summary>Wspólne ustawienia programu.</summary>
    private readonly BrokerIni settings = BrokerIni.GetBroker();
    /// <summary>Stan okna i motyw interfejsu.</summary>
    public WindowViewModel Shell { get; }
    /// <summary>Polecenia schowka oraz operacji na plikach.</summary>
    public FileOperationsViewModel Files { get; }
    /// <summary>Stan ładowania zdjęć dla bieżącego katalogu.</summary>
    public GalleryViewModel GalleryState { get; } = new();
    /// <summary>Kryteria wyszukiwania w bieżącym katalogu galerii.</summary>
    public PhotoSearchViewModel Search { get; }
    /// <summary>Ulubione, oceny, tagi i albumy wirtualne użytkownika.</summary>
    public LibraryViewModel Library { get; }
    /// <summary>Model drzewa katalogów.</summary>
    public DirectoryTreeViewModel FolderTree { get; }
    /// <summary>Ustawienia interfejsu i instalacji.</summary>
    public SettingsViewModel Preferences { get; }
    /// <summary>Korzenie udostępniane kontrolce drzewa.</summary>
    public ObservableCollection<TreeModel> Tree => FolderTree.Tree;
    /// <summary>Zdjęcia udostępniane aktywnemu widokowi.</summary>
    public ObservableCollection<Photo> Photos => GalleryState.Photos;
    /// <summary>Opcje kryterium i kierunku sortowania.</summary>
    public ObservableCollection<MenuRadioButton> MenuSort { get; } = [];

    /// <summary>Tryb zaznaczania zdjęć w widoku listy.</summary>
    [ObservableProperty]
    private SelectionMode curSelectionMode = SelectionMode.Single;
    /// <summary>Wysokość miniatur używana przy układaniu galerii.</summary>
    [ObservableProperty]
    private int thumbnailHeight = 200;
    /// <summary>Określa, czy wyświetlać podpisy miniatur.</summary>
    [ObservableProperty]
    private bool writings = true;
    /// <summary>Widoczność paska wyszukiwania w bieżącym oknie.</summary>
    [ObservableProperty] private bool showSearchBar;
    /// <summary>Przełączniki dotyczą wyłącznie galerii miniatur.</summary>
    public bool IsGallery => SelectedView is "Gallery" or "FList";
    public bool HasLibraryPanel => IsGallery;
    /// <summary>Węzeł wybrany w drzewie katalogów.</summary>
    public TreeModel? SelectedItem { get => FolderTree.SelectedItem; set => FolderTree.SelectedItem = value; }
    /// <summary>Ścieżka katalogu przypisana do sesji galerii.</summary>
    public string SelectedTreeItem => GalleryState.SelectedTreeItem;
    /// <summary>Identyfikator aktywnego widoku.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGallery))]
    [NotifyPropertyChangedFor(nameof(HasLibraryPanel))]
    private string selectedView = string.Empty;
    /// <summary>Kontrolka umieszczana w obszarze zawartości okna.</summary>
    [ObservableProperty]
    private object selectedViewModel = new();
    /// <summary>Tekst paska tytułowego.</summary>
    [ObservableProperty]
    private string windowTitle = Txt.Get("Message.PoligonImageViewer0", InstallationService.Version);
    /// <summary>Wersja uruchomionego programu.</summary>
    public string Version => Preferences.Version;
    /// <summary>Postęp przetwarzania zdjęć.</summary>
    public int FileLoaded => GalleryState.FileLoaded;
    /// <summary>Liczba plików do przetworzenia.</summary>
    public int FilesToLoad => GalleryState.FilesToLoad;
    /// <summary>Stan ładowania kolejnych stron galerii.</summary>
    public Marker Lock => GalleryState.Lock;
    /// <summary>Pamięć miniatur używana przez panel wirtualizujący.</summary>
    internal ThumbnailCache? Thumbnails => GalleryState.Thumbnails;
    /// <summary>Przekazuje do galerii żądanie kolejnej strony lub całej pozostałej listy.</summary>
    /// <param name="fullsize">Wartość <see langword="true"/> zleca wczytanie całej pozostałej listy.</param>
    /// <returns>Stan galerii po zakończeniu bieżącego zadania.</returns>
    public Task<Marker> LoadPartFileList(bool fullsize = false) => GalleryState.LoadPartFileList(fullsize);
    /// <summary>Określa, czy pokazać zachętę do dodania pierwszego katalogu.</summary>
    public bool FirstAdd => FolderTree.FirstAdd;

    /// <summary>Przywraca widok z zapisanych ustawień.</summary>
    public MainWindowViewModel() : this(string.Empty) { }
    /// <summary>Tworzy modele składowe i uwzględnia ścieżkę pliku przekazaną przy uruchomieniu.</summary>
    public MainWindowViewModel(string path)
    {
        FolderTree = new(settings);
        Preferences = new(settings, RefreshPreferencesAsync);
        Preferences.LanguageChanged += RefreshLanguage;
        Shell = new(settings);
        Files = new(FolderTree, GalleryState, settings, ReloadFileList) { RefreshAfterTransfer = RefreshAfterTransfer };
        Search = new(ApplySearch);
        var libraryPath = (Application.Current as App)?.LibraryPath ?? PhotoLibrary.DefaultPath;
        folders = new FolderHistory(Path.GetDirectoryName(libraryPath)!);
        Library = new(new PhotoLibrary(libraryPath), GalleryState,
            () => SelectedViewModel switch
            {
                Gallery view => view.Lista.SelectedItems.OfType<Photo>().ToArray(),
                GalleryCan canvas => canvas.Lista.SelectedItems.OfType<Photo>().ToArray(),
                _ => []
            },
            () => { Search.Reset(); StartGallery(GalleryState.SelectedTreeItem); }, new DialogService());
        GalleryState.Library = Library;
        Library.ChoicesChanged += RefreshLibraryLinks;
        RefreshLibraryLinks();
        GalleryState.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        FolderTree.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        Initialize(path);
    }

    /// <summary>Stosuje zapisane preferencje i odtwarza widoczne katalogi.</summary>
    private async Task RefreshPreferencesAsync(bool reset)
    {
        if (reset)
        {
            Shell.DarkMode = settings.SwitchToggleButton;
            MenuSort.Clear();
            LoadSortOptions(settings.Sortowaniekryterium, settings.Sortowaniekierunek);
        }
        StartGallery(null);
        await FolderTree.RefreshAsync();
        if (SelectedView is not ("Welcome" or "Settings")) ReloadFileList(SelectedItem);
    }

    /// <summary>Odtwarza widok, sortowanie oraz zaznaczenie przy uruchomieniu programu.</summary>
    private void Initialize(string path)
    {
        LoadSortOptions(settings.Sortowaniekryterium, settings.Sortowaniekierunek);
        string? initialPath = string.IsNullOrEmpty(path) ? SelectedTreePath : Path.GetDirectoryName(path);
        ShowView(SelectedViewWindow);
        StartGallery(initialPath);
        _ = FolderTree.BuildTreeAsync(initialPath);
    }

    /// <summary>Tworzy kontrolkę widoku, uwzględniając dawne nazwy galerii.</summary>
    private void ShowView(string? name)
    {
        RememberFolder();
        (string id, UserControl control) = name?.Trim() switch
        {
            "Gallery" or "Gallery2" or "GalleryCan" or "GaleryCan" => ("Gallery", (UserControl)new Gallery()),
            "FList" or "FDataGrid" => ("FList", new Gallery(true)),
            "Settings" => ("Settings", new Settings()),
            _ => ("Welcome", new Welcome())
        };
        SelectedView = id;
        SelectedViewModel = control;
    }

    /// <summary>Przywraca ostatni zapisany widok plików.</summary>
    [RelayCommand]
    private void ReloadView()
    {
        SelectedView = SelectedViewWindow;
        SelectionChanged(SelectedView);
    }

    /// <summary>Odświeża zawartość katalogu po edycji zdjęcia.</summary>
    public void RefreshGalleryAfterEdit(string pathToPhoto)
    {
        if (!string.IsNullOrEmpty(pathToPhoto)) ReloadFileList(SelectedItem);
    }

    /// <summary>Przełącza widok, zachowując możliwość powrotu z ustawień lub ekranu powitalnego.</summary>
    [RelayCommand]
    private void SelectionChanged(object sel)
    {
        if (sel is not string name || string.IsNullOrWhiteSpace(name)) return;
        if (name == SelectedView && name is "Settings" or "Welcome")
            name = SelectedViewWindow;
        ShowView(name);
        if (SelectedView is not ("Settings" or "Welcome"))
            SelectedViewWindow = SelectedView;
        ReloadFileList(SelectedItem);
    }

    /// <summary>Ponownie wczytuje zaznaczony katalog.</summary>
    [RelayCommand]
    private async Task MenuRefreshAsync()
    {
        if (settings.HideEmpty) await RefreshPreferencesAsync(false);
        else ReloadFileList(SelectedItem);
    }

    /// <summary>Zachowuje kolejność galerii również dla zaznaczeń poza ekranem.</summary>
    private string[] SelectedPaths(Gallery gallery)
    {
        var selected = gallery.Lista.SelectedItems.OfType<Photo>().ToHashSet();
        return Photos.Where(selected.Contains).Select(photo => photo.Path).ToArray();
    }

    /// <summary>Przeszukuje cały bieżący katalog lub bibliotekę na podstawie wybranej miniatury.</summary>
    [RelayCommand]
    private void FindSimilar(Photo? photo)
    {
        ShowSearchBar = true;
        if (photo == null)
        {
            Search.Error = Txt.Get("Message.SelectAReferencePhoto");
            return;
        }
        Search.FindSimilar(photo.Path);
    }

    /// <summary>Porównuje dwa zaznaczone zdjęcia bez zmiany zawartości galerii.</summary>
    [RelayCommand]
    private void Compare()
    {
        if (SelectedViewModel is not Gallery gallery) return;
        if (SelectedPaths(gallery) is not [var left, var right])
        {
            new DialogService().Show(new(Txt.Get("UI.ComparePhotos"),
                Txt.Get("Message.SelectExactlyTwoPhotosHoldCtrl")));
            return;
        }
        new View.ComparisonWindow(left, right, settings.AutoRotateExif)
            { Owner = Application.Current.MainWindow }.ShowDialog();
    }

    /// <summary>Przekazuje do podglądu migawkę zaznaczenia w kolejności galerii, również spoza ekranu.</summary>
    [RelayCommand]
    private async Task BatchAsync()
    {
        if (SelectedViewModel is not Gallery gallery) return;
        var paths = SelectedPaths(gallery);
        var dialogs = new DialogService();
        if (paths.Length == 0)
        {
            dialogs.Show(new(Txt.Get("UI.BatchOperations"), Txt.Get("Message.SelectPhotosUsingCtrlOrShift")));
            return;
        }
        var model = new BatchViewModel(paths, dialogs);
        var window = new View.BatchWindow { Owner = Application.Current.MainWindow, DataContext = model };
        window.ShowDialog();
        if (!model.Changed) return;
        if (model.Rename)
            Library.Relocate(model.Rows.Where(r => r.Succeeded).Select(r => (r.Source, (string?)r.Target)));
        if (!model.Rename && FolderTree.Find(model.Folder.Trim()) is TreeModel target)
        {
            var filter = settings.Filter;
            try { target.CountFiles = await Task.Run(() => DirectoryService.CountFiles(target.Path, filter)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                dialogs.Show(new(Txt.Get("Message.CountNotRefreshed"), ex.Message, error: true));
            }
        }
        await MenuRefreshAsync();
    }

    /// <summary>Zaznacza wszystkie wczytane zdjęcia lub czyści pełne zaznaczenie.</summary>
    [RelayCommand]
    private void SelectAll(object? parameter)
    {
        if (SelectedViewModel is Gallery gallery)
        {
            CurSelectionMode = SelectionMode.Multiple;
            if (gallery.Lista.SelectedItems.Count == Photos.Count) gallery.Lista.UnselectAll();
            else gallery.Lista.SelectAll();
            return;
        }
        int count = parameter is System.Collections.IList selected ? selected.Count : Photos.Count(photo => photo.IsSelected);
        bool select = count != Photos.Count;
        CurSelectionMode = SelectionMode.Multiple;
        foreach (var photo in Photos) photo.IsSelected = select;
    }

    /// <summary>Buduje grupy opcji sortowania i zaznacza zapisane wartości.</summary>
    private void LoadSortOptions(string kryterium, string kierunek)
    {
        MenuSort.Add(new("Nazwa", (kryterium == "Nazwa"),  "kryterium"));
        MenuSort.Add(new("Data", (kryterium == "Data"),  "kryterium"));
        MenuSort.Add(new("Wielkość", (kryterium == "Wielkość"),  "kryterium"));
        foreach (string key in new[] { "Format", "Rating", "Dimensions", "Taken" })
            MenuSort.Add(new(key, kryterium == key, "kryterium"));
        MenuSort.Add(new("Rosnąco", (kierunek == "Rosnąco"),  "kierunek"));
        MenuSort.Add(new("Malejąco", (kierunek == "Malejąco"),  "kierunek"));
    }

    internal void SortByColumn(string key)
    {
        bool reverse = settings.Sortowaniekryterium == key && settings.Sortowaniekierunek != "Malejąco";
        foreach (var item in MenuSort)
            item.IsChecked = item.Name == key || item.Name == (reverse ? "Malejąco" : "Rosnąco");
        ApplySort(MenuSort.First(item => item.Name == key));
    }

    /// <summary>Zapisuje wybraną opcję sortowania i ponownie odczytuje katalog.</summary>
    public void ApplySort(object? option)
    {
        if (option is not MenuRadioButton selected) return;
        foreach (var item in MenuSort.Where(item => item.Grupa == selected.Grupa))
            item.IsChecked = item == selected;
        settings.Sortowaniekierunek = MenuSort.First(item => item.IsChecked && item.Grupa == "kierunek").Name;
        settings.Sortowaniekryterium = MenuSort.First(item => item.IsChecked && item.Grupa == "kryterium").Name;
        ReloadFileList(SelectedItem);
    }

    /// <summary>Wybiera katalog i w razie potrzeby otwiera widok galerii.</summary>
    [RelayCommand]
    private void OpenFolder(TreeModel parameter)
    {
        if (parameter == null) return;
        if (Library.Active) { Library.Reset(); Search.Reset(); }
        SelectedItem = parameter;
        if (SelectedView is "Welcome" or "Settings")
        {
            string view = SelectedViewWindow is "FList" or "FDataGrid" ? "FList" : "Gallery";
            ShowView(view);
            SelectedViewWindow = view;
        }
        ReloadFileList(parameter);
    }

    /// <summary>Zmniejsza wysokość miniatur o jedną jednostkę.</summary>
    [RelayCommand]
    private void ThumbnailHeightMinus() { ThumbnailHeight--; }
    /// <summary>Zwiększa wysokość miniatur o jedną jednostkę.</summary>
    [RelayCommand]
    private void ThumbnailHeightPlus() { ThumbnailHeight++; }

    /// <summary>Zapamiętuje wybraną ścieżkę i odświeża listę plików.</summary>
    private void ReloadFileList(TreeModel? treeModel)
    {
        if (treeModel != null) FolderTree.SelectedPath = treeModel.Path;
        StartGallery(treeModel?.Path ?? SelectedTreePath);
    }

    /// <summary>Przywraca widok po transferze, także gdy zaznaczony plik opuścił katalog.</summary>
    private void RefreshAfterTransfer(TreeModel current, HashSet<string> removed)
    {
        var list = SelectedViewModel switch { Gallery g => g.Lista, GalleryCan c => c.Lista, _ => null };
        if (list == null) { ReloadFileList(current); return; }
        var scroll = list.GetScrollViewer();
        double offset = scroll?.VerticalOffset ?? 0;
        int index = list.SelectedIndex;
        bool focused = list.IsKeyboardFocusWithin;
        // Zachowaj istniejące kontenery i kolejkę kolejnych stron. Nie czyść galerii po upuszczeniu.
        if (removed.Count > 0 && !GalleryState.IsFiltered && Lock != Marker.Lock &&
            current.Path.Equals(GalleryState.SelectedTreeItem, StringComparison.OrdinalIgnoreCase) &&
            FilesToLoad - removed.Count == current.CountFiles)
        {
            var leaving = Photos.Where(p => removed.Contains(p.Path)).ToArray();
            int before = Photos.Take(Math.Max(0, index)).Count(p => removed.Contains(p.Path));
            int next = Math.Max(0, index - before);
            if (leaving.Length == removed.Count && (Lock == Marker.End || next < Photos.Count - leaving.Length))
            {
                foreach (var photo in leaving) Photos.Remove(photo);
                GalleryState.UpdateCount(current.CountFiles);
                if (list.SelectedIndex < 0 && index >= 0 && Photos.Count > 0)
                    list.SelectedIndex = Math.Min(next, Photos.Count - 1);
                list.UpdateLayout();
                if (focused && list.SelectedItem != null &&
                    list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) is ListBoxItem replacement)
                    replacement.Focus();
                scroll?.ScrollToVerticalOffset(offset);
                return;
            }
        }
        var selected = list.SelectedItems.OfType<Photo>().Select(p => p.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        selected.UnionWith(Photos.Where(p => p.IsSelected).Select(p => p.Path));
        string? active = (list.SelectedItem as Photo)?.Path ?? GalleryState.SelectedPhoto?.Path;
        var tile = list.GetListBoxItem(new Point(24, 24));
        if (index >= 0 && list.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem activeTile)
        {
            double top = activeTile.TranslatePoint(new Point(), list).Y;
            if (top < list.ActualHeight && top + activeTile.ActualHeight > 0) tile = activeTile;
        }
        string? anchor = (tile?.DataContext as Photo)?.Path;
        double y = tile?.TranslatePoint(new Point(), list).Y ?? 0;
        StartGallery(current.Path, position: new(Photos.Count, selected, anchor, Restore));

        void Restore()
        {
            var primary = Photos.FirstOrDefault(p => p.Path == active)
                ?? Photos.FirstOrDefault(p => selected.Contains(p.Path));
            // Po przeniesieniu ostatniego zdjęcia zaznacz poprzednie, a na granicy strony kolejne.
            if (primary == null && index >= 0 && Photos.Count > 0)
                primary = Photos[Math.Min(index, Photos.Count - 1)];
            if (primary != null) list.SelectedItem = primary;
            if (list.SelectionMode != SelectionMode.Single)
                foreach (var photo in Photos.Where(p => selected.Contains(p.Path)))
                    if (!list.SelectedItems.Contains(photo)) list.SelectedItems.Add(photo);
            if (scroll == null) return;
            var item = Photos.FirstOrDefault(p => p.Path == anchor) ?? (anchor == active ? primary : null);
            if (item != null)
            {
                list.ScrollIntoView(item);
                list.UpdateLayout();
                if (list.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem restored)
                {
                    if (focused && item == primary) restored.Focus();
                    offset = scroll.VerticalOffset + restored.TranslatePoint(new Point(), list).Y - y;
                }
            }
            scroll.ScrollToVerticalOffset(offset);
        }
    }

    /// <summary>Dobiera tryb ładowania do widoku. Dla ustawień i ekranu powitalnego zatrzymuje galerię.</summary>
    private void StartGallery(string? path, SearchCriteria? restored = null, GalleryPosition? position = null)
    {
        bool changed = !StringComparer.OrdinalIgnoreCase.Equals(path, SelectedTreeItem);
        if (position == null) RememberFolder();
        if (!HasLibraryPanel) Library.Reset();
        GalleryRequest? request = (string.IsNullOrWhiteSpace(path) && !Library.Active) || SelectedView is "Welcome" or "Settings"
            ? null : new(path ?? "", settings.Sortowaniekryterium, settings.Sortowaniekierunek, settings.Filter, IsGallery,
                SelectedView == "FList" && settings.ListIcons);
        if (restored != null) Search.Restore(restored);
        else if (request?.Paged != true || !string.Equals(path, GalleryState.SelectedTreeItem, StringComparison.OrdinalIgnoreCase))
            Search.Reset();
        if (request != null && !Library.Active && Search.Active == null)
        {
            folders.Visit(request.Folder);
            UpdateNavigation();
            if (changed || GalleryState.IsFiltered) position ??= RecallFolder(request.Folder);
        }
        GalleryState.Start(request, SelectedItem, Search.Active, position);
        WatchFolder(GalleryState.IsFiltered ? null : request);
    }

    /// <summary>Dodaje katalog do listy przeglądanych korzeni.</summary>
    public bool AddRootFolderToTree(string folder) => FolderTree.AddRoot(folder);
    /// <summary>Usuwa katalog z listy przeglądania bez zmian na dysku.</summary>
    public void RemoveFolder(string folder)
    {
        FolderTree.RemoveRoot(folder);
        if (SelectedItem != null && FolderTree.Find(SelectedItem.Path) == null)
        {
            SelectedItem = null;
            FolderTree.SelectedPath = string.Empty;
            StartGallery(null);
        }
    }
    /// <summary>Zatrzymuje ładowanie zdjęć i drzewa przed zamknięciem okna.</summary>
    public void StopLoading()
    {
        WatchFolder(null);
        SaveFolderPositions();
        ClearHistory();
        GalleryState.Cancel();
        FolderTree.Dispose();
    }

    /// <summary>Ostatnia ścieżka zapisana w ustawieniach drzewa.</summary>
    private string SelectedTreePath => FolderTree.SelectedPath;
    /// <summary>Widok plików przywracany po ponownym otwarciu programu.</summary>
    private string SelectedViewWindow
    {
        get => settings.SelectedView;
        set => SetProperty(settings.SelectedView, value, settings, static (u, n) => u.SelectedView = n);
    }
}
