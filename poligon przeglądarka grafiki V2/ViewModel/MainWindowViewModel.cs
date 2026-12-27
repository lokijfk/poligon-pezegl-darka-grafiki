using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;

using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.Control;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Printing;
using System.Printing.IndexedProperties;
using System.Reflection;
using System.Threading.Tasks.Dataflow;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using Application = System.Windows.Application;
using Path = System.IO.Path;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public partial class MainWindowViewModel : ObservableObject
{
    #region notatki
    /*
     * poprawić przenoszenie katalogu na inny dysk, systemow move tego nie obsługuje
     * 
     * generowanie tokena 
     * - można go zapisac w pliku bin jako sól do hasła do szyfrowania bazy danych
    using System.Security.Cryptography;
    byte[] randomBytes = new byte[32]; // 256 bitów
    RandomNumberGenerator.Fill(randomBytes);
    string token = Convert.ToBase64String(randomBytes);
    - dokończyć przenoszenie ustawień domyślnych do pliku ini
    - dodać odczyt ustawień domyslnych, resert do domyślnych itd...
    - dokończyć skalowanie miniatur i napisów pod nimi

    - poprawić widok do wyświetlania pełnoekranowego
    - dodać widok z miniaturami w liście prewijanej na dole i dużym podglądem na górze

    - dodać obsługę wielu monitorów

    przejąeć zapiski w PhotosLoadImae(CancellationToken token)
    dodać ładowanie krokowe listy miniatur, żeby nie blokować UI, bo przy dużej ilości plików to trwa długo i blokuje UI
    */
    #endregion notatki

    #region Properties and [observableProperty]
    #region Collection
    private readonly BrokerIni BrokerIni = BrokerIni.GetBroker();
    public GalleryViewModel GalleryState { get; } = new();
    public DirectoryTreeViewModel FolderTree { get; }
    public SettingsViewModel Preferences { get; }
    public ObservableCollection<TreeModel> Tree => FolderTree.Tree;
    public ObservableCollection<Photo> Photos => GalleryState.Photos;

    /// <summary>
    /// lista wyliczeniowa możliwości sortowania
    /// </summary>  
    public ObservableCollection<string> TypSotowania { get; set; } = ["Nazwa", "Data", "Wielkość"];


    public ObservableCollection<MenuRadioButton> MenuSort { get; set; } = []; 
    
    public ObservableCollection<Extension> Extensions { get; set; } = [];

    #endregion Collection

    [ObservableProperty]
    private SelectionMode _CurSelectionMode = SelectionMode.Single;    

    //============================================
    [ObservableProperty]
    private int _ThumbnailHeight = 200;

    //============================================
    [ObservableProperty]
    private bool _Writings = true;
    public TreeModel? SelectedItem { get => FolderTree.SelectedItem; set => FolderTree.SelectedItem = value; }
    public string SelectedTreeItem => GalleryState.SelectedTreeItem;

    [ObservableProperty]
    private string _SelectedView = string.Empty;//do wywołania zmiany widoku

    /// <summary>
    /// objekt żródłowy dla aktualnie wyświetlanego widoku
    /// </summary>
    [ObservableProperty]
    private object _selectedViewModel = new();

    [ObservableProperty]
    private string _WindowTitle = "Poligon - Przeglądarka Grafiki";

    [ObservableProperty]
    private bool _SwitchTglButton;

    [ObservableProperty]
    private bool restoreButton = false;

    [ObservableProperty]
    private bool maximizeButton = false;

    [ObservableProperty]
    private double _MaxHeight = SystemParameters.MaximizedPrimaryScreenHeight;

    public string Version => Preferences.Version;
    public int FileLoaded => GalleryState.FileLoaded;
    public int FilesToLoad => GalleryState.FilesToLoad;
    public Marker Lock => GalleryState.Lock;
    internal ThumbnailCache? Thumbnails => GalleryState.Thumbnails;
    public Task<Marker> LoadPartFileList(bool fullsize = false) => GalleryState.LoadPartFileList(fullsize);
    public bool FirstAdd => FolderTree.FirstAdd;


    private bool _cut = false;
    
    public string Pattern { get => @"\.(" + string.Join("|", BrokerIni.Extension.Split(',')) + ")";}    
    private string[] patternArray => BrokerIni.ImageExtensions;

    #region Private

    /// <summary>
    /// zmienna wspomagająca wklejanie plików do katalogu wybranego w menu kontekstowym drzewa
    /// </summary>
    private TreeModel? MenuSelectedTreeItem = null;
    #endregion Private
    #endregion Properties and [observableProperty]       

    #region RelayCommand menu

    [RelayCommand]
    private void ShowDialog()
    {
        //Debug.WriteLine($"ShowDialog called");
        ShowDialogProgresBarr();
    }

    [RelayCommand]
    private void ReloadView()
    {
        //Debug.WriteLine($"reload view - selectView: {SelectedViewWindow}");
        //ChangeView(SelectedViewWindow);
        SelectedView = SelectedViewWindow;//to na wszelki wypadek
        SelectionChanged(SelectedView);
    }

    public void RefreshGalleryAfterEdit(string PathToPhoto)
    {
        if (!string.IsNullOrEmpty(PathToPhoto)) ReloadFileList(SelectedItem);
    }


    public int IndexOf(object item)
    {
        var e = Photos.GetEnumerator();
        var idx = 0;
        while (e.MoveNext())
        {
            if (Equals(item, e.Current))
                return idx;
            else
                idx++;
        }
        //if we've got this far it means that the item is either filtered out
        //or is not in the source collection
        return -1;
    }

    /// <summary>
    /// obsługa zmiany widoków, polecenie z parametrem
    /// </summary>
    /// <param name="sel">nazwa widoku, wielkość liter jest ważna</param>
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
    private void DeleteFolderTreeItem()
    {
        if (MenuSelectedTreeItem != null)
        {
            DeleteFolder(MenuSelectedTreeItem);
            /*
            var parent = MenuSelectedTreeItem.Parent;
            Debug.WriteLine($"Parent: {parent} Parent children count: " + parent.Children.Count);
            if (parent.Children.Count == 0)
            {
                parent.IsExpanded = false;
            }*/
            MenuSelectedItem(null);
        }
    }

    #region Menu snd InputBindings
    [RelayCommand(CanExecute = nameof(ClipboardListenerResoult))]
    private void MenuPaste()
    {
        if (Clipboard.ContainsFileDropList())
        {
            var fileList = Clipboard.GetFileDropList();//zwraca StringCollection i taką kolekcję trzeba tam podawać
            foreach (var file in fileList)
            {
                if ((File.Exists(file))&&(System.IO.Path.GetExtension(file) is string ext))
                {
                    if(patternArray.Contains(ext.ToLower()))
                    {
                        if (MenuSelectedTreeItem != null)
                        {
                            //to do wklejania do katalogu wskazanego poprzez context menu w drzewie
                            MoveFileToFolder(file, MenuSelectedTreeItem, !_cut);
                            //MenuSelectedTreeItem = null;
                        }
                        else
                            //to do wklejania do aktualnie wybranego katalogu w drzewie
                            MoveFileToFolder(file, SelectedTreePath, !_cut);
                    }
                }
            }
            MenuSelectedTreeItem = null;
            Clipboard.Clear();
            _ = RefreshClipboardListenerResoult();
        }
    }

    public void MenuSelectedItem(object parameter)
    {
        if (parameter is TreeModel ti)
        {
            MenuSelectedTreeItem = ti;            
        }
    }

    /// <summary>
    /// wklejanie ze skrótów klawiaturowych (CTRL+V) z schowka systemowego
    /// </summary>
    [RelayCommand]
    private void MenuPasteInputBindings()
    {
        MenuPaste();
    }

    /// <summary>
    /// kopiowanie do schowka systemowego zaznaczonych elementów w galerii (CTRL+C)
    /// </summary>
    /// <param name="parameter">lista zaznaczonych elementów podan z XAML</param>
    [RelayCommand]
    private void MenuCopy(object parameter)
    {
        _=CopyX(GetCollection(parameter));
    }

    /// <summary>
    /// Wycinanie do schowka systemowego zaznaczonych elementów w galerii (CTRL+X)
    /// </summary>
    /// <param name="parameter">lista zaznaczonych elementów podan z XAML</param>
    [RelayCommand]
    private void MenuCut(object parameter)
    {
        _cut = CopyX(GetCollection(parameter));
    }

    private StringCollection?  GetCollection(object parameter)
    {
        if (parameter is System.Collections.IList ph)
        {
            return [.. ph.Cast<Photo>().Select(static p => p.Path)];
        }
        return null;
    }


    /// <summary>
    /// metoda wykonawcza dla kopiowani i wycinania elementów do schowka systemowego
    /// </summary>
    /// <param name="param">lista zaznaczonych elementów podan z XAML</param>
    /// <returns></returns>
    private bool CopyX(StringCollection? param = null)
    {
        StringCollection paths;
        if (param == null)
        {
            paths = [.. Photos.Where(static p => p.IsSelected).Select(static p => p.Path)];
        }
        else
        {
            paths = param;
        }

        if (paths.Count > 0)
        {
            //StringCollection paths = [.. pathsFx];
            Clipboard.SetFileDropList(paths);
            _cut = false;
            _ = RefreshClipboardListenerResoult();
            return true;
        }
        _ = RefreshClipboardListenerResoult();
        return false;
    }

    /// <summary>
    /// (F5) odświeżanie listy plików w aktualnie wybranym katalogu
    /// </summary>
    [RelayCommand]
    private void MenuRefresh()
    {
        //Debug.WriteLine("MenuRefresh called.");
        RefreshFileList();
    }

    /// <summary>
    /// blokada wklejania jeżeli w schowku nie ma odpowiednich plików
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MenuPasteCommand))]
    private bool _ClipboardListenerResoult = false;

    /// <summary>
    /// odświerza stan schowka systemowego pod kątem czy są tam pliki które można wkleić
    /// </summary>
    /// <returns></returns>
    public bool RefreshClipboardListenerResoult()
    {
        //Debug.WriteLine("RefreshClipboardListenerResoult called.");
        //Match m;
        if (Clipboard.ContainsFileDropList())
        {
            //Debug.WriteLine("Clipboard contains FileDropList data.");//to jest
            try
            {
                var fileList = Clipboard.GetFileDropList();//zwraca StringCollection i taką kolekcję trzeba tam podawać
                foreach (var file in fileList)
                {
                    if (System.IO.Path.GetExtension(file) is string ext)
                    {
                        if (ExtO(ext)) { ClipboardListenerResoult = true; return true; }
                    }
                }
            } catch(Exception ex) 
            {
                Log.Write(LogLevel.Error, "Error occurred while processing clipboard data: " + ex.Message);
                Debug.WriteLine("Error occurred while processing clipboard data: " + ex.Message);
            }
        }
        else
        {
            ClipboardListenerResoult = false;
            //return false;
        }
        return false;
    }

    /// <summary>
    /// do menu delete z menu kontekstowego galerii &&(DELETE)
    /// </summary>
    /// <param name="parameter">lista zaznaczonych elementów podan z XAML</param>
    [RelayCommand]
    private void DeleteThumbnails(object parameter)
    {
        if (parameter is System.Collections.IList ph)
        {
            DeleteFile([.. ph.Cast<Photo>()]);
        }
        /*
        else
        {            
            DeleteFile([.. Photos.Where(static p => p.IsSelected)]);
        } */
    }

    /// <summary>
    /// usuwa plik poza kosz
    /// </summary>
    /// <param name="parameter"></param>
    [RelayCommand]
    private void DeleteFileStrong(object parameter)
    {
        if (parameter is System.Collections.IList ph)
        {
            Photo[] photos = [.. ph.Cast<Photo>()];
            if (photos.Length == 0 || MessageBox.Show($"Trwale usunąć zaznaczone pliki ({photos.Length}) z pominięciem Kosza?",
                "Trwałe usuwanie", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            foreach (Photo p in photos)
            {
                if (BrokerFile.DeleteFileStrong(p.Path))
                {
                    if (Photos.Remove(p))
                    {
                        string pathFile = Path.GetDirectoryName(p.Path);
                        int x = GetCountFiles(pathFile);
                        SelectedItem.CountFiles = x;
                        //można zrobić metodę ToolBarStatusRefresh() i tam to wszystko wrzucić
                        // ze sprawdzeniem ilości plików w aktualnie wyświetlanym katalogu
                        //FilesToLoad = x.ToString();
                        //FileLoaded = x.ToString();
                        RefreshStatusBarFileCount();
                    }
                else MessageBox.Show($"Nie udało się usunąć pliku {p.Path}");
            }
            }
        }
    }

    [RelayCommand]
    private void SelectAll(object parameter)
    {
        //to będzie zaznaczanie wszystkich elementów w widoku galerii lub liście
        //Debug.WriteLine("SelectAll");
        if (Photos != null && Photos.Count > 0)
        {
            bool sel = true;
            if ((parameter is System.Collections.IList ph) && (ph != null))
            {
                if (ph.Count == Photos.Count)
                {
                    sel = false;
                }
            }
            else
            {
                //Debug.WriteLine("SelectAll: parameter is null or not IList");
                sel = GetCountSelectedItem() != Photos.Count;
                //Debug.WriteLine("SelectAll: sel set to: " + sel + ", GetCountSelectedItem: "+GetCountSelectedItem());
            }
            CurSelectionMode = SelectionMode.Multiple;
            foreach (var photo in Photos)
            {
                photo.IsSelected = sel;
            }
        }
    }

    [RelayCommand]
    private void TestMethod(object parameter)
    {
        Debug.WriteLine("TestMethod klik: " + parameter.ToString());

        foreach (var item in parameter as System.Collections.IList)
        {
            if (item is Photo p)
            {
                Debug.WriteLine("path: " + p.Path);
            }
        }
    }
    #endregion

    #region toolbar menuitem


    public void SortAD(object DC)
    {
        if (DC is MenuRadioButton par)
        {
            string grupa = par.Grupa;
            MenuSort.Where(q => q.Grupa == grupa).ToList().ForEach(x => x.IsChecked = false);
            par.IsChecked = true;

            string kryterium = MenuSort.Where(q => q.IsChecked && q.Grupa == "kryterium").Select(q => q.Name).ToArray()[0].ToString();
            string kierunek = MenuSort.Where(predicate: q => q.IsChecked && q.Grupa == "kierunek").Select(q => q.Name).ToArray()[0].ToString();
            Sortowaniekierunek = kierunek;
            Sortowaniekryterium = kryterium;
            ReloadFileList(SelectedItem);
        }
    }

    #endregion

    //[RelayCommand]
    //private void DataGridLDoubleClick(object parameter)
    //{
    //    Debug.WriteLine("LBM klik: " + parameter.ToString());
    //}



    /// <summary>
    /// zwraca ilość zaznaczonych elementów w Photos
    /// </summary>
    /// <returns></returns>
    private int GetCountSelectedItem()
    {
        //Photo[] photos = [.. Photos.Where(static p => p.IsSelected)];
        //return photos.Length;
        return ((Photo[]) [.. Photos.Where(static p => p.IsSelected)]).Length;
    }



    /// <summary>
    /// odśwież ilość plików w pasku statusu (po przenoszeniu, kopiowaniu, wycinaniu)
    /// ale teraz jest to błędne bo powinno odejmować pliki a nie równać oba parametry
    /// </summary>
    private void RefreshStatusBarFileCount()
    {
        if (SelectedItem != null)
        {
            SelectedItem.CountFiles = GetCountFiles(SelectedItem.Path);
            GalleryState.UpdateCount(SelectedItem.CountFiles);
        }
    }

    #endregion

    #region Konstruktory
    public MainWindowViewModel() : this(string.Empty) { }

    public MainWindowViewModel(string path)
    {
        FolderTree = new(BrokerIni);
        Preferences = new(BrokerIni);
        GalleryState.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        FolderTree.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        Initialize(path);
    }

    /// <summary>
    /// uzupełnia listę źródłową menu sortowania
    /// </summary>
    /// <param name="kryterium"></param>
    /// <param name="kierunek"></param>
    private void LoadSortowanie(string kryterium, string kierunek)
    {
        MenuSort.Add(new("Nazwa", (kryterium == "Nazwa"),  "kryterium"));
        MenuSort.Add(new("Data", (kryterium == "Data"),  "kryterium"));
        MenuSort.Add(new("Wielkość", (kryterium == "Wielkość"),  "kryterium"));
        MenuSort.Add(new("Rosnąco", (kierunek == "Rosnąco"),  "kierunek"));
        MenuSort.Add(new("Malejąco", (kierunek == "Malejąco"),  "kierunek"));
    }

    private void Initialize(string path)
    {
        if (CurMainWindowState == WindowState.Minimized)
            CurMainWindowState = WindowState.Normal;
        // MenuSort.Add(new { NAme="Nazwa", IsChecked= false,Value= 0 });
        //uzupełnianie menu sortowania       
        LoadSortowanie(Sortowaniekryterium, Sortowaniekierunek);
        SwitchTglButton = SwitchToggleButton;
        SwitchThemeMode();
        ButtonRefresh();
        string? initialPath = string.IsNullOrEmpty(path) ? SelectedTreePath : Path.GetDirectoryName(path);
        ShowView(SelectedViewWindow);
        StartGallery(initialPath);
        _ = FolderTree.BuildTreeAsync(initialPath);
    }

    #endregion

    private void ShowView(string? name)
    {
        // Starsze pliki INI mogą zawierać nazwy wycofanych widoków.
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

    #region Folders and Files
    #region Sortowanie
    private string Sortowaniekryterium
    {
        get => BrokerIni.Sortowaniekryterium;
        set => SetProperty(BrokerIni.Sortowaniekryterium, value, BrokerIni, static (u,n) => u.Sortowaniekryterium = n);
    }

    private string Sortowaniekierunek
    {
        get =>BrokerIni.Sortowaniekierunek;
        set => SetProperty(BrokerIni.Sortowaniekierunek, value, BrokerIni, static (u,n) => u.Sortowaniekierunek = n);
    }
    #endregion
       
    public void RenameFile(Photo photo, string newName)
    {
        try
        {
            string target = SafeFiles.Rename(photo.Path, newName, false);
            PhotoHelper.Rename(photo, target);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Błąd zmiany nazwy pliku");
            Log.Write(LogLevel.Error, "Nie zmieniono nazwy pliku: " + ex.Message);
        }
    }

    public void RenameFolder(TreeModel treeModel, string newName)
    {
        if (treeModel == null) return;
        try
        {
            var node = treeModel.GetSelfFromParent() ?? treeModel;
            string target = SafeFiles.Rename(treeModel.Path, newName, true);
            node.Name = newName;
            node.Path = target;
            node.Children.Clear();
            node.Addchild(DirectoryService.ScanFolder(target, patternArray, default).Children);
            if (node == SelectedItem) ReloadFileList(node);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Błąd zmiany nazwy folderu");
            Log.Write(LogLevel.Error, "Nie zmieniono nazwy folderu: " + ex.Message);
        }
    }

    /// <summary>
    /// sprawdza czy podany plik istnieje w  Photos
    /// czyli aktualnie wyświetlanym katalogu
    /// </summary>
    /// <param name="path"></param>
    /// <returns></returns>
    public bool FileIsFolder(string file)
    {
        if (File.Exists(file))
        {
            foreach (var photo in Photos)
            {
                if (photo.Path == file) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// co ja tu miałem na myśli?? chyba jest błędne
    /// </summary>
    /// <param name="treeModel"></param>
    /// <param name="newName"></param>
    /// <returns></returns>
    public bool DirectroyExists(TreeModel treeModel, string newName)
    {
        string path = Path.Combine(treeModel.Path, newName);
        if (File.Exists(path)) { return true; }
        return false;
    }


    /// <summary>
    /// dodawanie folderu na dysku
    /// </summary>
    /// <param name="path"></param>
    /// <returns></returns>
    private string AddFolder(string path)
    {
        //tu ma być robiony katalog o nazwie "nowy katalog"
        //najpierw zrobić sprawdzanie czy taki istnieje jak istnieje to dodajemy (1) itd

        string cat = "Nowy katalog";
        var newPath = System.IO.Path.Combine(path, cat);
        int i = 1;
        while (Directory.Exists(newPath))
        {
            cat = "Nowy katalog (" + i.ToString() + ")";
            newPath = System.IO.Path.Combine(path, cat);
            i++;
        }
        try
        {            
            Directory.CreateDirectory(newPath);
            return cat;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Nie utworzono folderu");
            Log.Write(LogLevel.Error, "Nie utworzono folderu: " + ex.Message);
        }
        return String.Empty;
    }

    /// <summary>
    /// dodawanie folderu do aktywnego drzewa, generowane automatycznie, nie przetestowane
    /// </summary>
    /// <param name="treeModel"></param>
    /// <returns></returns>
    public TreeModel AddFolder(TreeModel treeModel)
    {
        if (treeModel != null)
        {
            string x = AddFolder(treeModel.Path);//dodaje "nowy folder" do podanej ścieżki
            if (x != string.Empty)// jeżeli się udało to...
            {                
                treeModel.Children.Clear();
                treeModel.Addchild(DirectoryService.ScanFolder(treeModel.Path, patternArray, default).Children);
                treeModel.IsExpanded = true;
                var yuz = treeModel.Children.FirstOrDefault(f => f.Name == x);
               //var index = treeModel.Children.IndexOf(yuz);
                //Debug.WriteLine("AddFolder - new folder index: " + index.ToString());
                return yuz;
            }
            //return null;
        }
        return null;
    }

    /// <summary>
    /// inicjuje usuwanie folderu z dysku do kosza, aktualizuje drzewo
    /// </summary>
    /// <param name="treeModel"></param>
    public bool DeleteFolder(TreeModel treeModel)
    {
        if (treeModel != null)
        {
            bool x = DeleteFolder(treeModel.Path);
            if (x)
            {
                var xuz = treeModel.GetSelfFromParent();
                if (xuz != null)
                {   var parent = xuz.Parent;
                    parent = parent.GetSelfFromParent();
                    _ = (xuz.Parent?.Children.Remove(xuz));
                    if (parent != null && parent.Children.Count == 0)
                    {                        
                        parent.IsExpanded = false;
                    }
                }
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Usuwanie folderu z dysku do kosza
    /// </summary>
    /// <param name="folder"></param>
    /// <returns></returns>
    private bool DeleteFolder(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return false;
        if (!Directory.Exists(folder)) return false;
        try
        {
            BrokerFile.DeleteDirectory(folder);            
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Nie usunięto folderu");
            Log.Write(LogLevel.Error, "Nie usunięto folderu: " + ex.Message);
        }
        return false;
    }

    public void DeleteFile(Photo[] photos)
    {
        if (photos == null) return;
        foreach (var photo in photos)
            DeleteFile(photo.Path);
    }
    private void DeleteFile(string file)
    {
        if (string.IsNullOrEmpty(file)) return;
        if (!File.Exists(file)) return;
        try
        {
            if (BrokerFile.DeleteFile(file))
            {
                if (Photos.FirstOrDefault(p => p.Path == file) is Photo x)
                {
                    _ = Photos.Remove(x);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
    }

    /// <summary>
    /// sparwdza czy podana ext jest w patternArray
    /// sprawdza czy obsługiwane rozszerzenie pliku jest obsługiwane
    /// </summary>
    /// <param name="Ext"></param>
    /// <returns></returns>
    public bool ExtO(string Ext)
    {
        if(patternArray.Contains(Ext.ToLower()))
        {
            return true;
        }
        return false;        
    }

    #endregion Folders and Files

    #region okna dialogowe - nie wykożystane
    /*
    private async Task<string> ShowDialog(SimpledialogViewModel DC)
    {
        //tak wszystko działa, pozostaje pododawać metody żeby mozna było wywołać jedno okno do różnych celów
        // DC = new SimpledialogViewModel { Name = string.Empty, WindowName = "Podaj nazwę nowej bazy", Hint = "Nazwa bazy" };
        object? view = new SimpleDialog
        {
            DataContext = DC
        };

        object? result = await DialogHost.Show(view, "RootDialog", null, null, ClosedEventHandler);

        //Debug.WriteLine("Dialog was closed, the CommandParameter used to close it was: " + (result ?? "NULL")+" - " + DC.Name);

        if ((result != null) && (bool)result)
        {
            return DC.Name;
        }
        return "";
    }
    */

    private async Task<string> ShowDialogAddFolder(TreeModel treeModel, string newName)
    {
        object? view = new SimpleDialog();
        object? result = await DialogHost.Show(view, "RootDialog", null, null, ClosedEventHandler);
        return "";
    }

    private async Task<string> ShowDialogProgresBarr()
    {
        //Debug.WriteLine($"ShowDialogProgresBarr called  ");//to jest wywoływane ale nie wyświetla okna dialogowego
        object? view = new ProgresDialog { WindowName = "Copy Or Move File To Folder" };// dodać resztę...
        object? result = await DialogHost.Show(view, "WindowDialogHost", OpenDialogOpenedEventArgs_SDPB, null, ClosedEventHandler_SDPB);
        var x = result as DialogHost;
        //var session = x.CurrentSession;
        //if (session != null)
        //{
        //    session.Close();
        //}
        
        return "";
    }

    //tego urzyć żeby sprawdzić czy okno jest jeszcze otwarte
    // i zamknąć je z poziomu kodu jeżeli jest otwarte
    // Podsumowanie:
    //     Retrieve the current dialog session for a DialogHost
    //
    // Parametry:
    //   dialogIdentifier:
    //     The identifier to use to retrieve the DialogHost
    //
    // Zwraca:
    //     The DialogSession if one is in process, or null
    //public static DialogSession? GetDialogSession(object? dialogIdentifier)
    //{
    //    return GetInstance(dialogIdentifier).CurrentSession;
    //}

    private void OpenDialogOpenedEventArgs_SDPB(object sender, DialogOpenedEventArgs eventArgs)
    {
        //Debug.WriteLine("OpenDialogOpenedEventArgs_SDPB called");
        var x = eventArgs.Session;

        if (x != null)
        {
            Debug.WriteLine("OpenDialogOpenedEventArgs_SDPB - Session is not null");
            //x.Close();// ok zamyka okno z poziomu kodu, trzeba przesłać sesję gdzieś na zewnątrz do wykożystania
            //DialogHost.Close("WindowDialogHost");//to działa, nie muszę niczego przekazywać !!!
        }
    }

    private void ClosedEventHandler_SDPB(object sender, DialogClosedEventArgs eventArgs)
    {
        //ok - to działa i po anulowaniu można próbować zatrzymać kopiowanie / przenoszenie plików
        //jak okno jest zamknięte z poziomu kodu to zwraca null w eventArgs.Parameter, jeżeli z poziomu przycisku to zwraca true/false
        Debug.WriteLine("You can intercept the closed event here (1)." + eventArgs.Parameter);
        if(eventArgs.Parameter is bool param)
        {
            Debug.WriteLine("ClosedEventHandler_SDPB - parameter: " + param);//ok mamy bool 
            //jeżeli jest false to można próbować anulować operację
        }
    }

    private void ClosedEventHandler(object sender, DialogClosedEventArgs eventArgs)
    {
        //to jest opcjonalne, na razie zostawiam może jeszcze wykozystam
        Debug.WriteLine("You can intercept the closed event here (1)." + eventArgs.Parameter);
    }

    private void ClosingEventHandler(object sender, DialogClosingEventArgs eventArgs)
    {
        //to jest opcjonalne, na razie zostawiam może jeszcze wykozystam
        Debug.WriteLine("You can intercept the closed event here (10)." + eventArgs.Parameter);
    }
    #endregion okna

    #region DragDrop

    public void MoveFileToFolder(string[] dataStrings, bool copy = false)
    {
        foreach (var dataString in dataStrings)
        {
            if (!FileIsFolder(dataString))
            {
                string newDestinyPath = Path.Combine(SelectedItem.Path, Path.GetFileName(dataString));
                if (copy)
                {
                    //BrokerFile.CopyFile(dataString, newDestinyPath);
                    MoveFileToFolder(dataString, SelectedTreePath, true);
                }
                else
                {
                    //BrokerFile.MoveFile(dataString, newDestinyPath);
                    MoveFileToFolder(dataString, SelectedTreePath, false);
                }
            }
        }
    }

    /// <summary>
    /// przenoszenie plików  i katalogów a w drzewie
    /// </summary>
    /// <param name="dataStrings"></param>
    /// <param name="target"></param>
    /// <param name="copy"></param>
    public void MoveFileToFolder(string[] dataStrings, TreeModel target, bool copy = false)
    {
        foreach (var dataString in dataStrings)
        {
            //jeżeli nie jest to plik a jest katalogiem to przenosimy katalog do katalogu docelowego
            if (!File.Exists(dataString) && Directory.Exists(dataString))
            {
                if (dataString != target.Path)
                {
                    TransferFolder(dataString, target.Path, copy);
                }else Log.Write(LogLevel.Warning, $"MoveFoderToFolder - katalog źródłowy i docelowy są takie same: {dataString} == {target.Path}");
                //Log.Write(LogLevel.Info, "MoveFileToFolder: przenoszenie katalogów z poziomu przenoszenia plików jest wyłączone");

            }
            else
            {
                Log.Write(LogLevel.Info, $"MoveFileToFolder(string[] dataStrings, TreeModel target, bool copy = false) - {dataString}");
                MoveFileToFolder(dataString, target, copy);

                //jak przenosimy plik do tego samego katalogu to zmienia jego nazwę zamast wstrzymać się
            }
        }
    }


    /// <summary>
    /// zwraca kolor tła dla elementu docelowego przy przeciąganiu plików
    /// </summary>
    /// <returns></returns>
    public Brush GetDropCollor()
    {
        //Debug.WriteLine($"GetDropCollor called: {DropCollor}");
        //return DefaultSettings.DropCollor;
        return Preferences.DropCollor;
    }

    /// <summary>
    /// przenosi katalog do innego katalogu, aktualizuje drzewo
    /// </summary>
    /// <param name="folder">Katalog źródłowy, przenoszony</param>
    /// <param name="DestinyPath">Katalog docelowy</param>
    /// <exception cref="FileNotFoundException">wywoływane jeżeli któryś z katalogów nie istnieje</exception>
    private void TransferFolder(string folder, string DestinyPath, bool copy)
    {
        Debug.WriteLine("Move Foder To Folder - przenoszenie KATALOGU do katalogu");
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(DestinyPath))
        {   
            Log.Write(LogLevel.Warning, "MoveFoderToFolder: Katalog żródłowy lub docelowy nie istnieje");
            throw new FileNotFoundException("Katalog żródłowy lub docelowy nie istnieje");
        }
        if (folder == DestinyPath)
        {
            Log.Write(LogLevel.Warning, "MoveFoderToFolder: ścieżka źródłowa i docelowa są takie same");
            Debug.WriteLine("MoveFoderToFolder: ścieżka źródłowa i docelowa są takie same");
            return;
        }
        string newDestinyPath = Path.Combine(DestinyPath, folder.Substring(folder.LastIndexOf('\\') + 1));

        //jeżeli katalog źródłowy nie jest plikiem i jest katalogiem i katalog docelowy istnieje
        //i nie istnieje katalog docelowy z tą samą nazwą co przenoszony katalog
        if ((!File.Exists(folder)) && (Directory.Exists(folder)) && (Directory.Exists(DestinyPath))
            && (!Directory.Exists(newDestinyPath)))
        {
            try
            {
                SafeFiles.TransferDirectory(folder, newDestinyPath, copy);
                //Tree.Flatten()

                TreeModel? TreeFoldr = null, TreeDestinyPath = null;
                foreach (var tree in Tree)//wybór właściwego drzwa
                {
                    //ograniczamy niepotrzebe szukanie w drzewach
                    if (TreeDestinyPath == null)
                        TreeDestinyPath = tree.GetElementByPath(DestinyPath);
                    if (TreeFoldr == null)
                        TreeFoldr = tree.GetElementByPath(folder);
                    //jeżeli oba zostały znalezione to przerywamy pętlę
                    if ((TreeFoldr != null) && (TreeDestinyPath != null)
                        && (TreeFoldr.Path == folder) && (TreeDestinyPath.Path == DestinyPath)
                        ) break;
                    else
                    {
                        TreeFoldr = null;
                        TreeDestinyPath = null;
                    }
                }
                if ((TreeFoldr != null) && (TreeDestinyPath != null) && (TreeFoldr.Path != string.Empty)
                    && (TreeDestinyPath.Path != string.Empty))
                {
                    var xuz = TreeFoldr.GetParent();
                    Debug.Assert(xuz != null);
                    TreeDestinyPath.Children.Clear();
                    TreeDestinyPath.Addchild(DirectoryService.ScanFolder(TreeDestinyPath.Path, patternArray, default).Children);
                    TreeDestinyPath.IsExpanded = true;
                    TreeDestinyPath.IsSelected = true;
                    SelectedItem = TreeDestinyPath;

                    if (xuz != null)
                    {
                        xuz.Children.Clear();
                        xuz.IsExpanded = true;
                        xuz.IsSelected = true;// to powodowało problemy z zaznaczeniem i był zaznaczany i ładowany katalog główny
                        xuz.Addchild(DirectoryService.ScanFolder(xuz.Path, patternArray, default).Children);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write(LogLevel.Error, "MoveFoderToFolder: błąd przenoszenia katalogu: " + ex.Message);
                MessageBox.Show(ex.Message, "Nie ukończono operacji na folderze");
            }
            if (!copy) ReloadFileList(SelectedItem);
        }
        else if ((Directory.Exists(newDestinyPath))) Log.Write(LogLevel.Warning, "MoveFoderToFolder: katalog już istnieje: " + newDestinyPath);//tu przydało by się okno z zapytaniem czy scalić?? czy anulować??
    }


     /// <summary>
    /// usuwa przeniesione pliki z kolekcji Photos
    /// </summary>
    /// <param name="photos">lista plików do usunięcia</param>
    public void RemoveFileFromPhotos(List<Photo> photos)//zmienić nawę na list
    {
        //wszystkie operacje na Photos zatrzymują generowanie miniatur, trzeba ustawiać znacznik i wznawiać w jakiś sposób
        //ale wcześniej warto przerywać tak żeby nie było błędu, albo raczej go przewidzieć !!!
        //odejmować też pliki z "kolejki" znacznika plików na pasku statusu - statusbar
        // zwrócić uwagę na zmiany ilości plików

        //urzywane  tylko w module galerii
        //może da sie przerobić jakoś?? do przemyslenia
        photos.ForEach(photo => { Photos.Remove(photo); });
    }


    
    /// <summary>
    /// to jest do wrzucania plików do aktualnmie wyświetlanego folderu w listbox
    /// </summary>
    /// <param name="file"></param>
    /// <param name="copy"></param>
    //public void MoveFileToFolder(string file, bool copy = false)
    //{        
    //    if (string.IsNullOrEmpty(file)) return;
    //    if (!File.Exists(file)) return;
    //    string ViewPath = SelectedTreePath;//katalog zaznaczony w drzewie katalogów, galeria nie ma do niego dostępu
    //    MoveFileToFolder(file, ViewPath, copy);
    //}

    /// <summary>
    /// przenosi plik do katalogu docelowego, aktualizuje kolekcję Photos i liczbę plików w katalogu docelowym
    /// </summary>
    /// <param name="file">plik do przeniesienia</param>
    /// <param name="path">katalog docelowy</param>
    /// <param name="copy">czy kopiować, domyślnie False</param>
    private void MoveFileToFolder(string file, TreeModel path, bool copy = false)
    {
        //Debug.WriteLine("Move File To Folder - przenoszenie PLIKU do katalogu");
        //jak przenosimy plik do tego samego katalogu to zmienia jego nazwę zamast wstrzymać się

        //odświeża listę plików jeżeli nie podano pliku i katalogu docelowego i nie kopiujemy
        if ((file == String.Empty) && (path == null) && !copy)
        {            
            RefreshFileList();
            return;
        }

        //to mi się nie podoba,przemysleć i sprawdzić
        //czy to nie miało na celu kopiowania drzewa katalogów?
        //if (string.IsNullOrEmpty(file) || !File.Exists(file) || !Directory.Exists(path.Path) || !Path.HasExtension(file))
        //{
        //    Debug.WriteLine("MoveFileToFolder: niepoprawny plik lub katalog docelowy");

        //    return;
        //}
        //List<string> files = [.. Directory.GetFiles(p).Where(f => patternArray.Contains(System.IO.Path.GetExtension(f).ToLower()))];
        if (string.IsNullOrEmpty(file) || !File.Exists(file) || !Directory.Exists(path.Path) || !Path.HasExtension(file))
        {
            //Debug.WriteLine("MoveFileToFolder: niepoprawny plik lub katalog docelowy"); 
            Log.Write(LogLevel.Warning, "MoveFileToFolder: nieobsługiwany format pliku: " + Path.GetExtension(file).ToLower()+" lub nie istniejący katalog docelowy: " + path.Path);
            return;
        }

        //to poniżej poprawić na metodęz brokerfile, ale metoda z brokerfile musi i tak pobierać tablicę rozszeżeń z mv to błędne koło        
        //tu zrobić sprawdzanie a tam wysyłać już do kopiowania/przenoszenia pliku do katalogu docelowego
        if (ExtO(Path.GetExtension(file).ToLower()))
        {
            string newFilePath = FileMove(file, path.Path, copy);
            if (string.IsNullOrEmpty(newFilePath)) return;
            string pathFile = System.IO.Path.GetDirectoryName(file);
            path.CountFiles = GetCountFiles(path.Path);//dodaje liczbę plików w katalogu docelowym
            SelectedItem.CountFiles = GetCountFiles(SelectedItem.Path);

            RefreshStatusBarFileCount();
            if (!copy)
                _ = Photos.Remove(Photos.FirstOrDefault(i => i.Path == file));

                        
            if (SelectedTreePath == path.Path)
            {

                if (!GalleryState.AddPhoto(newFilePath)) ReloadFileList(SelectedItem);//to jako ostateczność
            }
        }
        else Log.Write(LogLevel.Warning, "MoveFileToFolder: nieobsługiwany format pliku: " + Path.GetExtension(file).ToLower());
    }

    /// <summary>
    /// metoda wykożystywana w menu paste i w listbox drop
    /// </summary>
    /// <param name="file"></param>
    /// <param name="path"></param>
    /// <param name="copy"></param>
    /// <returns></returns>
    /// 
    public bool MoveFileToFolder(string file, string path, bool copy = false)
    {
        if(GetTreeModel(path) is TreeModel treeModel)
        {
            MoveFileToFolder(file, treeModel, copy);
            return true;
        }

        return false;
    }

    //public bool MoveFileToFolder(string file, string path, bool copy = false)
    //{

    //    if ((file == String.Empty) && (path == String.Empty) && !copy)
    //    {
    //        //czyszczenie kolekcji po przeniesieniu pliku do np explorera plików
    //        RefreshFileList();
    //        return false;
    //    }


    //    if (string.IsNullOrEmpty(file) || !File.Exists(file) || !Directory.Exists(path) || !Path.HasExtension(file))
    //    {
    //        Log.Write("MoveFileToFolder: brak pliku lub katalogu docelowego: " + Path.GetExtension(file).ToLower());
    //        return false;
    //    }
    //    //List<string> files = [.. Directory.GetFiles(p).Where(f => patternArray.Contains(System.IO.Path.GetExtension(f).ToLower()))];

    //    if (ExtO(Path.GetExtension(file).ToLower()))
    //    {
    //        string newFilePath = FileMove(file, path, copy);//przenoszenie/kopiowanie pliku
    //        string pathFile = System.IO.Path.GetDirectoryName(file);
    //        //to dlatego że Tree jest tablicą kilku drzew
    //        //wyszukiwanie właściwego drzewa


    //        //jeżeli to przeniosę do innych metod to będzie można inaczej to zorganizować
    //        foreach (var treeItem in Tree)
    //        {
    //            TreeModel? item = treeItem.GetElementByPath(path);
    //            if (item != null) item.CountFiles = GetCountFiles(item.Path);//dodaje liczbę plików w katalogu docelowym
    //            item = treeItem.GetElementByPath(pathFile);
    //            if (item != null) item.CountFiles = GetCountFiles(item.Path);//odejmuje liczbę plików w katalogu źródłowym
    //            RefreshStatusBarFileCount();
    //        }


    //        //jeżeli nie kopiujemy to usuwamy go z Photos o ile tam istnieje
    //        if (!copy) _ = Photos.Remove(Photos.FirstOrDefault(i => i.Path == file));

    //        if (SelectedTreePath == path)
    //        {
    //            if (!GalleryState.AddPhoto(newFilePath))
    //            {
    //                //Debug.WriteLine("MoveFileToFolder -- ReloadFileList");
    //                ReloadFileList(SelectedItem);
    //            }//to jako ostateczność
    //        }
    //        return true;
    //    }
    //    else
    //    {
    //        Log.Write(LogLevel.Warning, "MoveFileToFolder: nieobsługiwany format pliku: " + Path.GetExtension(file).ToLower());
    //        //Debug.WriteLine("MoveFileToFolder: nieobsługiwany format pliku: " + Path.GetExtension(file).ToLower());
    //    }

    //    return false;
    //}


    private TreeModel? GetTreeModel(string path) => FolderTree.Find(path);

    /// <summary>
    /// przenoszenie pliku do innego katalogu
    /// </summary>
    /// <param name="path">katalog docelowy</param>
    /// <param name="file">plik ze ścieżką</param>
    public void MoveFileToFolder(string file, object pathX, bool copy = false)
    {
        //czy da się zamienic string na object i testować jaki to jest typ ??
        // dalej podejmować działania zgodne z typem ojektu czyli string lub treeModel??
        string path = string.Empty;
        if(pathX is string)
        {
            path = (string)pathX;
        }
        else if (pathX is TreeModel)
        {
            path = ((TreeModel)pathX).Path;
        }
        else
        {
            Log.Write("MoveFileToFolder: nieobsługiwany typ katalogu docelowego");
            return;
        }



        //Debug.WriteLine("MoveFileToFolder(string file, string path, bool copy");
        if ((file == String.Empty) && (path == String.Empty) && !copy)
        {
            //czyszczenie kolekcji po przeniesieniu pliku do np explorera plików
            RefreshFileList();
            return;
        }


        if (string.IsNullOrEmpty(file) || !File.Exists(file) || !Directory.Exists(path) || !Path.HasExtension(file))
        {
            if (!File.Exists(file) && Directory.Exists(file))
            {
                //MoveFoderToFolder(file, path); //przenieść jako osobną metodę
                Log.Write("MoveFileToFolder: przenoszenie katalogu do katalogu docelowego nie jest obsługiwane");
                return;
            }
            Log.Write("MoveFileToFolder: brak pliku lub katalogu docelowego: " + Path.GetExtension(file).ToLower());
            return;
        }
        //List<string> files = [.. Directory.GetFiles(p).Where(f => patternArray.Contains(System.IO.Path.GetExtension(f).ToLower()))];

        if (ExtO(Path.GetExtension(file).ToLower()))
        {            
            string newFilePath = FileMove(file, path, copy);//przenoszenie/kopiowanie pliku
            if (string.IsNullOrEmpty(newFilePath)) return;
            string pathFile = System.IO.Path.GetDirectoryName(file);
            //to dlatego że Tree jest tablicą kilku drzew
            //wyszukiwanie właściwego drzewa


            //jeżeli to przeniosę do innych metod to będzie można inaczej to zorganizować
            foreach (var treeItem in Tree)
            {
                TreeModel? item = treeItem.GetElementByPath(path);
                if (item != null) item.CountFiles = GetCountFiles(item.Path);//dodaje liczbę plików w katalogu docelowym
                item = treeItem.GetElementByPath(pathFile);
                if (item != null) item.CountFiles = GetCountFiles(item.Path);//odejmuje liczbę plików w katalogu źródłowym
                RefreshStatusBarFileCount();
            }
            //jeżeli nie kopiujemy to usuwamy go z Photos o ile tam istnieje
            if (!copy) _ = Photos.Remove(Photos.FirstOrDefault(i => i.Path == file));

            if (SelectedTreePath == path)
            {
                //to trzeba przerobić bo przy 1000 plików jest to bardzo widoczne i uciążliwe
                //tu trzeba wygenerować nową ścieżkę pliku, chyba że dostaniemy ją z przeniesienia
                //if (newFilePath != String.Empty && cts != null)
                //{
                //    var token = cts.Token;
                //    if (!token.IsCancellationRequested)
                //    {
                //        //Debug.WriteLine("load file: " + imFile.value);

                //        Photo p = new Photo(newFilePath);
                //        p.Image = new BitmapImage(new Uri(@"pack://application:,,,/img/g1.png")); 
                //        //Photos.Add(p);//dodaje na końcu
                //        Photos.Insert(0, p);//dodaje na początku albo w wyznaczonym miejscu
                //        //p.AddToken(token);
                //        //jak zrobić żeby to było odpalane przez interfejs? a nie tutaj
                //        _ = p.Load(token);
                //    }
                //}
                //else ReloadFileList(SelectedItem);//to jako ostateczność
                if (!GalleryState.AddPhoto(newFilePath))
                {
                    //Debug.WriteLine("MoveFileToFolder -- ReloadFileList");
                    ReloadFileList(SelectedItem);
                }//to jako ostateczność
            }
        }
        else
        {
            Log.Write("MoveFileToFolder: nieobsługiwany format pliku: " + Path.GetExtension(file).ToLower());
            //Debug.WriteLine("MoveFileToFolder: nieobsługiwany format pliku: " + Path.GetExtension(file).ToLower());
        }
    }


    /// <summary>
    /// sprawdzenie czy path istnieje i skopiowanie lub przeniesienie tam pliku
    /// </summary>
    /// <param name="file">ścieżka żródłowa do przenoszonego pliku</param>
    /// <param name="path">ścieżka docelowa</param>
    /// <param name="copy">true - kopiowanie, false - przenoszenie</param>
    /// <returns>string: zwraca nowąścieżkę pliku z nazwą lub String.Empty jak pojawią się błędy</returns>
    private string FileMove(string file, string path, bool copy = false)
    {
        if (string.IsNullOrEmpty(path) || file == null || !Directory.Exists(path))
            return string.Empty;
        try
        {
            Log.Write(LogLevel.Info, $"{(copy ? "Copy" : "Move")} file: {file} to {path}");
            return SafeFiles.TransferFile(file, path, copy);
        }
        catch (Exception ex)
        {
            Log.Write(LogLevel.Error, $"Error occurred while moving file: {ex.Message}");
            MessageBox.Show(ex.Message, "Nie ukończono operacji na pliku");
            return String.Empty;
        }
    }

    /**
     * odświeżenie listy plików w aktualnie przeglądanym katalogu
     * wykożystywane w dragdrop przy przenoszeniu plików
     */
    private void RefreshFileList()
    {
        ReloadFileList(SelectedItem);
        //to dlatego że Tree jest tablicą kilku drzew
        foreach (var treeItem in Tree)
        {
            TreeModel? item = treeItem.GetElementByPath(SelectedItem.Path);
            if (item != null) item.CountFiles = GetCountFiles(item.Path);//odejmuje liczbę plików w katalogu
        }
    }

    #endregion DragDrop

    #region Clipboard

    public void CopyToClipboard()
    {
        Clipboard.SetData(DataFormats.FileDrop, "A String");
        //Clipboard.SetText(ToString());
    }


    #endregion

    #region Tree and View

    [RelayCommand]
    /// <summary>   
    /// wywoływane przy kliknięciu LBM na drzewie - zmiana przeglądanego katalogu
    /// </summary>
    /// <param name="parameter"></param>
    private void TreeModelLBMClick(TreeModel parameter)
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

    private int GetCountFiles(string path) => DirectoryService.CountFiles(path, patternArray);

    private void ReloadFileList(TreeModel? treeModel)
    {
        if (treeModel != null) FolderTree.SelectedPath = treeModel.Path;
        StartGallery(treeModel?.Path ?? SelectedTreePath);
    }

    private void StartGallery(string? path)
    {
        GalleryRequest? request = string.IsNullOrWhiteSpace(path) || SelectedView is "Welcome" or "Settings"
            ? null : new(path, Sortowaniekryterium, Sortowaniekierunek, patternArray, SelectedView == "Gallery");
        GalleryState.Start(request, SelectedItem);
    }

    public bool AddRootFolderToTree(string folder) => FolderTree.AddRoot(folder);
    public void RemoveFolder(string folder) => FolderTree.RemoveRoot(folder);

    public void StopLoading()
    {
        GalleryState.Cancel();
        FolderTree.Dispose();
    }

    #region zapis/odczyt z ini
    private string SelectedTreePath => FolderTree.SelectedPath;
    private string SelectedViewWindow
    {
        get => BrokerIni.SelectedView;
        set => SetProperty(BrokerIni.SelectedView, value, BrokerIni, static (u, n) => u.SelectedView = n);
    }
    #endregion
    #endregion Tree and View

    #region Theme Window
    [RelayCommand]
    private void SwitchThemeMode()
    {
        PaletteHelper palette = new PaletteHelper();
        var theme = palette.GetTheme();
        if (SwitchTglButton)
        {
            Color primaryColor = Colors.Blue;
            theme.SetPrimaryColor(primaryColor);
            Color secondaryColor = Colors.Violet;
            theme.SetSecondaryColor(secondaryColor);
            theme.SetBaseTheme(BaseTheme.Dark);
        }
        else
        {
            Color primaryColor = Colors.Red;
            theme.SetPrimaryColor(primaryColor);
            Color secondaryColor = Colors.Yellow;
            theme.SetSecondaryColor(secondaryColor);
            theme.SetBaseTheme(BaseTheme.Light);
        }
        palette.SetTheme(theme);
        SwitchToggleButton = SwitchTglButton;
    }


    private bool SwitchToggleButton
    {
        get => BrokerIni.SwitchToggleButton;
        set => SetProperty(BrokerIni.SwitchToggleButton, value, BrokerIni, static (u, n) => u.SwitchToggleButton = n);        
    }



    private Color PrimaryColor
    {
        get => BrokerIni.PrimaryColor;
        set => SetProperty(BrokerIni.PrimaryColor, value, BrokerIni, static (u, n) => u.PrimaryColor = n);
    }

    private Color SecondaryColor
    {
        get => BrokerIni.SecondaryColor;
        set => SetProperty(BrokerIni.SecondaryColor, value, BrokerIni, static (u, n) => u.SecondaryColor = n);
    }

    #endregion Theme Window

    #region WindowState
    [RelayCommand]
    private void onCmdMin()
    {
        CurMainWindowState = WindowState.Minimized;
        // jak jest zamykany to nie należy zapisywać ustawieńzminimalizowanego bo są problemy
        // przewidziec i rozwiązać
    }

    [RelayCommand]
    private void onCmdMax()
    {   //tu można zostawić sam stan a wielkość i połozenie przeniesć do brokera
        // tam zmienią przy zmianie stanu
        if (CurMainWindowState == WindowState.Normal)
        {
            LastWidth = Width;
            LastHeihgt = Height;
            LastTop = Top;
            LastLeft = Left;
            CurMainWindowState = WindowState.Maximized;
            ContentMax = "2";
            //ButtonRefresh();

        }
        else
        {
            CurMainWindowState = WindowState.Normal;
            ContentMax = "1";
            Width = LastWidth;
            Height = LastHeihgt;
            Top = LastTop;
            Left = LastLeft;
            //ButtonRefresh();
        }
    }
    [RelayCommand]
    private void ButtonRefresh()
    {
        //Debug.WriteLine("ButtonRefresh: CurMainWindowState: " + CurMainWindowState.ToString());
        if (CurMainWindowState == WindowState.Normal)
        {
            RestoreButton = false;
            MaximizeButton = true;
        }
        else if (CurMainWindowState == WindowState.Maximized)
        {
            RestoreButton = true;
            MaximizeButton = false;

        }
    }

    //[RelayCommand]
    //private void Test()
    //{
    //    Debug.WriteLine("Test");
    //}

    //[RelayCommand]
    //private void Initialized()
    //{
    //    Debug.WriteLine("onInitialized");
    //    MessageBox.Show("onInitialized");
    //}



    [ObservableProperty]
    private string _ContentMax = string.Empty;

    private double LastWidth
    {
        get => BrokerIni.LastWidth;
        set => SetProperty(BrokerIni.LastWidth, value, BrokerIni, static (u, n) => u.LastWidth = n);
    }
    private double LastHeihgt
    {
        get => BrokerIni.LastHeihgt;
        set => SetProperty(BrokerIni.LastHeihgt, value, BrokerIni, static (u, n) => u.LastHeihgt = n);
    }
    private double LastTop
    {
        get => BrokerIni.LastTop;
        set => SetProperty(BrokerIni.LastTop, value, BrokerIni, static (u, n) => u.LastTop = n);
    }
    private double LastLeft
    {
        get => BrokerIni.LastLeft;
        set => SetProperty(BrokerIni.LastLeft, value, BrokerIni, static (u, n) => u.LastLeft = n);
    }



    public WindowState CurMainWindowState
    {
        get => BrokerIni.CurMainWindowState;
        set => SetProperty(BrokerIni.CurMainWindowState, value, BrokerIni, static (u, n) => u.CurMainWindowState = n);
    }

    public string CurMainWindowStateString
    {
        get => BrokerIni.CurMainWindowState.ToString();
        set => SetProperty(BrokerIni.CurMainWindowStateString, value, BrokerIni, static (u, n) => u.CurMainWindowStateString = n);
    }

    public double Width
    {
        get => BrokerIni.WindowWidth;
        set => SetProperty(BrokerIni.WindowWidth, value, BrokerIni, static (u, n) => u.WindowWidth = n);
    }

    public double Height
    {
        get => BrokerIni.WindowHeight;
        set => SetProperty(BrokerIni.WindowHeight, value, BrokerIni, static (u, n) => u.WindowHeight = n);
    }

    public double Top
    {
        get => BrokerIni.WindowTop;
        set => SetProperty(BrokerIni.WindowTop, value, BrokerIni, static (u, n) => u.WindowTop = n);
    }

    public double Left
    {
        get => BrokerIni.WindowLeft;
        set => SetProperty(BrokerIni.WindowLeft, value, BrokerIni, static (u, n) => u.WindowLeft = n);
    }
    

    #endregion WindowState
}
