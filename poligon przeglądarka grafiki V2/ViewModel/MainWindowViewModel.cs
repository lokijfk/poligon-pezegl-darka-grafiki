using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.Control;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;
public partial class MainWindowViewModel : ObservableObject
{
    private readonly BrokerIni settings = BrokerIni.GetBroker();
    public WindowViewModel Shell { get; }
    public FileOperationsViewModel Files { get; }
    public GalleryViewModel GalleryState { get; } = new();
    public DirectoryTreeViewModel FolderTree { get; }
    public SettingsViewModel Preferences { get; }
    public ObservableCollection<TreeModel> Tree => FolderTree.Tree;
    public ObservableCollection<Photo> Photos => GalleryState.Photos;
    public ObservableCollection<MenuRadioButton> MenuSort { get; } = [];

    [ObservableProperty]
    private SelectionMode curSelectionMode = SelectionMode.Single;
    [ObservableProperty]
    private int thumbnailHeight = 200;
    [ObservableProperty]
    private bool writings = true;
    public TreeModel? SelectedItem { get => FolderTree.SelectedItem; set => FolderTree.SelectedItem = value; }
    public string SelectedTreeItem => GalleryState.SelectedTreeItem;
    [ObservableProperty]
    private string selectedView = string.Empty;
    [ObservableProperty]
    private object selectedViewModel = new();
    [ObservableProperty]
    private string windowTitle = "Poligon - Przeglądarka Grafiki";
    public string Version => Preferences.Version;
    public int FileLoaded => GalleryState.FileLoaded;
    public int FilesToLoad => GalleryState.FilesToLoad;
    public Marker Lock => GalleryState.Lock;
    internal ThumbnailCache? Thumbnails => GalleryState.Thumbnails;
    public Task<Marker> LoadPartFileList(bool fullsize = false) => GalleryState.LoadPartFileList(fullsize);
    public bool FirstAdd => FolderTree.FirstAdd;

    public MainWindowViewModel() : this(string.Empty) { }
    public MainWindowViewModel(string path)
    {
        FolderTree = new(settings);
        Preferences = new(settings);
        Shell = new(settings);
        Files = new(FolderTree, GalleryState, settings, ReloadFileList);
        GalleryState.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        FolderTree.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        Initialize(path);
    }

    private void Initialize(string path)
    {
        LoadSortOptions(settings.Sortowaniekryterium, settings.Sortowaniekierunek);
        string? initialPath = string.IsNullOrEmpty(path) ? SelectedTreePath : Path.GetDirectoryName(path);
        ShowView(SelectedViewWindow);
        StartGallery(initialPath);
        _ = FolderTree.BuildTreeAsync(initialPath);
    }

    private void ShowView(string? name)
    {
        (string id, UserControl control) = name?.Trim() switch
        {
            "Gallery" or "Gallery2" => ("Gallery", (UserControl)new Gallery()),
            "GalleryCan" or "GaleryCan" => ("GalleryCan", new GalleryCan()),
            "FList" => ("FList", new FileList()),
            "FDataGrid" => ("FDataGrid", new FileDataGrid()),
            "Settings" => ("Settings", new Settings()),
            _ => ("Welcome", new Welcome())
        };
        SelectedView = id;
        SelectedViewModel = control;
    }

    [RelayCommand]
    private async Task ShowDialogAsync() =>
        await DialogHost.Show(new ProgresDialog { WindowName = "Copy Or Move File To Folder" }, "WindowDialogHost");

    [RelayCommand]
    private void ReloadView()
    {
        SelectedView = SelectedViewWindow;
        SelectionChanged(SelectedView);
    }

    public void RefreshGalleryAfterEdit(string pathToPhoto)
    {
        if (!string.IsNullOrEmpty(pathToPhoto)) ReloadFileList(SelectedItem);
    }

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

    [RelayCommand]
    private void MenuRefresh() => ReloadFileList(SelectedItem);

    [RelayCommand]
    private void SelectAll(object? parameter)
    {
        int count = parameter is System.Collections.IList selected ? selected.Count : Photos.Count(photo => photo.IsSelected);
        bool select = count != Photos.Count;
        CurSelectionMode = SelectionMode.Multiple;
        foreach (var photo in Photos) photo.IsSelected = select;
    }

    private void LoadSortOptions(string kryterium, string kierunek)
    {
        MenuSort.Add(new("Nazwa", (kryterium == "Nazwa"),  "kryterium"));
        MenuSort.Add(new("Data", (kryterium == "Data"),  "kryterium"));
        MenuSort.Add(new("Wielkość", (kryterium == "Wielkość"),  "kryterium"));
        MenuSort.Add(new("Rosnąco", (kierunek == "Rosnąco"),  "kierunek"));
        MenuSort.Add(new("Malejąco", (kierunek == "Malejąco"),  "kierunek"));
    }

    public void ApplySort(object? option)
    {
        if (option is not MenuRadioButton selected) return;
        foreach (var item in MenuSort.Where(item => item.Grupa == selected.Grupa))
            item.IsChecked = item == selected;
        settings.Sortowaniekierunek = MenuSort.First(item => item.IsChecked && item.Grupa == "kierunek").Name;
        settings.Sortowaniekryterium = MenuSort.First(item => item.IsChecked && item.Grupa == "kryterium").Name;
        ReloadFileList(SelectedItem);
    }

    [RelayCommand]
    private void OpenFolder(TreeModel parameter)
    {
        if (parameter == null) return;
        SelectedItem = parameter;
        if (SelectedView is "Welcome" or "Settings")
        {
            string view = SelectedViewWindow is "GalleryCan" or "GaleryCan" ? "GalleryCan" : "Gallery";
            ShowView(view);
            SelectedViewWindow = view;
        }
        ReloadFileList(parameter);
    }

    [RelayCommand]
    private void ThumbnailHeightMinus() { ThumbnailHeight--; }
    [RelayCommand]
    private void ThumbnailHeightPlus() { ThumbnailHeight++; }

    private void ReloadFileList(TreeModel? treeModel)
    {
        if (treeModel != null) FolderTree.SelectedPath = treeModel.Path;
        StartGallery(treeModel?.Path ?? SelectedTreePath);
    }

    private void StartGallery(string? path)
    {
        GalleryRequest? request = string.IsNullOrWhiteSpace(path) || SelectedView is "Welcome" or "Settings"
            ? null : new(path, settings.Sortowaniekryterium, settings.Sortowaniekierunek, settings.ImageExtensions, SelectedView == "Gallery");
        GalleryState.Start(request, SelectedItem);
    }

    public bool AddRootFolderToTree(string folder) => FolderTree.AddRoot(folder);
    public void RemoveFolder(string folder) => FolderTree.RemoveRoot(folder);
    public void StopLoading()
    {
        GalleryState.Cancel();
        FolderTree.Dispose();
    }

    private string SelectedTreePath => FolderTree.SelectedPath;
    private string SelectedViewWindow
    {
        get => settings.SelectedView;
        set => SetProperty(settings.SelectedView, value, settings, static (u, n) => u.SelectedView = n);
    }
}
