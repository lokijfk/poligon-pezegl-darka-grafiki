using poligon_pezeglądarka_grafiki.View.Control;

using poligon_pezeglądarka_grafiki.Services;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View;
using poligon_pezeglądarka_grafiki.View.ext;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Path = System.IO.Path;
//using static MaterialDesignThemes.Wpf.Theme;





namespace poligon_pezeglądarka_grafiki;

/// <summary>Główne okno przeglądarki z drzewem katalogów i wymiennym widokiem plików.</summary>
public partial class MainWindow : Window
{
    /*NOTATKI
     * !!! dodać startowe ustawienie w ini oraz w ustawieniach programu przycisk przywracania do ustawień starowych
     * niby są ale każde jest poustawiane gdzieś indziej, można je zostawić jako awaryjne ale nadal się przydzadzą opowiednio zbudowane
     * dodać resztę skrótów klawiszowych do tego okna
     * trzeba dodać obsługę błędów przy dodawaniu folderu do drzewa
     * dodać obsługę błędów przy przenoszeniu plików
     * dodać obsługę błędów przy zmianie nazwy folderu
     * dodać obsługę błędów przy usuwaniu folderu
     * 
     * zrobić nowy widok z miniatruami, ma ładować miniatury w zależności od wielkości kolejnej
     * i sprawszać czy się zmieści, jak się zmiesci to dodaje a jak nie to przechodzi do kolejnej linijki 
     * i tam ją dodaje 
     * 
     */
    #region Zmienne prywatne
    /// <summary>Węzeł wskazany przy otwieraniu menu kontekstowego.</summary>
    private TreeViewItem? menuSelectedItem = null;
    /// <summary>Oryginalny pędzel tekstu przywracany po przeciąganiu.</summary>
    private System.Windows.Media.Brush? temp;

    //protected override void OnContentRendered(EventArgs e)
    //{
    //    base.OnContentRendered(e);

    //}

    /// <summary>Zegar opóźniający działania zależne od zdarzeń myszy.</summary>
    private System.Windows.Threading.DispatcherTimer? dispatcherTimer = null;
    /// <summary>Węzeł oczekujący na automatyczne rozwinięcie.</summary>
    private TreeViewItem? treeViewItemToEx = null;

    #endregion Zmienne prywatne

    /// <summary>Inicjuje elementy głównego okna.</summary>
    public MainWindow()
    {
        InitializeComponent();
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Print, PrintImage,
            (_, e) => e.CanExecute = SelectedPrintPath() != null));
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Open, OpenDocumentFile));
        DragGesture<TreeModel>.Attach(TreeViewX, p => TreeViewX.GetItem(p)?.DataContext as TreeModel, DragFolder);
    }

    /// <summary>Rozpoczyna pokaz w aktywnym widoku miniatur lub listy plików.</summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || e.Key != Key.F5 || e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None ||
            e.OriginalSource is TextBox || DataContext is not MainWindowViewModel vm ||
            vm.SelectedViewModel is not FrameworkElement view || view.FindName("Lista") is not ListBox list ||
            list.Items.Count == 0 || (list.SelectedItem ?? list.Items[0]) is not Photo photo) return;
        e.Handled = true;
        ViewWindow.Open(list, photo, true);
    }

    /// <summary>Przechwytuje pozycję, gdy panel galerii nadal jest podłączony do okna.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && DataContext is MainWindowViewModel vm) vm.RememberFolder();
    }

    /// <summary>Zatrzymuje ładowanie danych przy zamknięciu okna.</summary>
    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is MainWindowViewModel vm) vm.StopLoading();
        base.OnClosed(e);
    }

    #region Window

    /// <summary>Rejestruje obsługę komunikatów po utworzeniu uchwytu okna.</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ((HwndSource)PresentationSource.FromVisual(this)).AddHook(HookProc);
    }

    /// <summary>Dopasowuje obszar maksymalizacji do obszaru roboczego monitora.</summary>
    public static IntPtr HookProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            MINMAXINFO mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);

            if (monitor != IntPtr.Zero)
            {
                MONITORINFO monitorInfo = new MONITORINFO();
                monitorInfo.cbSize = Marshal.SizeOf<MONITORINFO>();
                _ = GetMonitorInfo(monitor, ref monitorInfo);
                RECT rcWorkArea = monitorInfo.rcWork;
                RECT rcMonitorArea = monitorInfo.rcMonitor;
                mmi.ptMaxPosition.X = Math.Abs(rcWorkArea.Left - rcMonitorArea.Left);
                mmi.ptMaxPosition.Y = Math.Abs(rcWorkArea.Top - rcMonitorArea.Top);
                mmi.ptMaxSize.X = Math.Abs(rcWorkArea.Right - rcWorkArea.Left);
                mmi.ptMaxSize.Y = Math.Abs(rcWorkArea.Bottom - rcWorkArea.Top);
            }

            Marshal.StructureToPtr(mmi, lParam, true);
        }

        return IntPtr.Zero;
    }

    /// <summary>Komunikat Windows żądający ograniczeń rozmiaru i położenia okna.</summary>
    private const int WM_GETMINMAXINFO = 0x0024;

    /// <summary>Flaga wyboru najbliższego monitora dla okna poza ekranem.</summary>
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    /// <summary>Pobiera uchwyt monitora dla okna.</summary>
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);

    /// <summary>Odczytuje wymiary monitora i jego obszaru roboczego.</summary>
    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    /// <summary>Prostokąt w układzie współrzędnych systemu Windows.</summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT(int left, int top, int right, int bottom)
    {
        /// <summary>Współrzędna lewej krawędzi.</summary>
        public int Left = left;
        /// <summary>Współrzędna górnej krawędzi.</summary>
        public int Top = top;
        /// <summary>Współrzędna prawej krawędzi.</summary>
        public int Right = right;
        /// <summary>Współrzędna dolnej krawędzi.</summary>
        public int Bottom = bottom;
    }

    /// <summary>Dane monitora przekazywane przez interfejs Win32.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        /// <summary>Rozmiar struktury w bajtach.</summary>
        public int cbSize;
        /// <summary>Granice całego monitora.</summary>
        public RECT rcMonitor;
        /// <summary>Obszar dostępny po uwzględnieniu paska zadań.</summary>
        public RECT rcWork;
        /// <summary>Flagi monitora, w tym oznaczenie monitora głównego.</summary>
        public uint dwFlags;
    }

    /// <summary>Para współrzędnych lub wymiarów używana przez Win32.</summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT(int x, int y)
    {
        /// <summary>Składowa pozioma.</summary>
        public int X = x;
        /// <summary>Składowa pionowa.</summary>
        public int Y = y;
    }

    /// <summary>Ograniczenia rozmiaru i położenia okna systemowego.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MINMAXINFO
    {
        /// <summary>Pole zarezerwowane przez system.</summary>
        public POINT ptReserved;
        /// <summary>Wymiary zmaksymalizowanego okna.</summary>
        public POINT ptMaxSize;
        /// <summary>Położenie zmaksymalizowanego okna.</summary>
        public POINT ptMaxPosition;
        /// <summary>Minimalny rozmiar przy przeciąganiu krawędzi.</summary>
        public POINT ptMinTrackSize;
        /// <summary>Maksymalny rozmiar przy przeciąganiu krawędzi.</summary>
        public POINT ptMaxTrackSize;
    }

    #endregion Window

    #region zdarzenia textbox   

    /// <summary>Przygotowuje pole do edycji nazwy katalogu.</summary>
    private void TextBoxActivate(TextBox textBox)
    {
        try
        {
            if (textBox != null)
            {
                if (textBox.GetSisTextBlock() is not TextBlock textBlock) return;
                if (menuSelectedItem == null) menuSelectedItem = textBlock.GetTreeViewItem();
                if ((menuSelectedItem != null) && (textBlock != null))
                {
                    textBlock.Visibility = Visibility.Collapsed;
                    textBox.Height = menuSelectedItem.ActualHeight;//a jak to idzie z double click?
                    textBox.MaxHeight = textBox.FontSize * 1.5;
                    textBox.Width = menuSelectedItem.ActualWidth;
                    textBox.Margin = new Thickness(0, 0, 0, 0);
                    textBox.Padding = new Thickness(0, 0, 0, 0);
                    textBox.BorderThickness = new Thickness(0);//obramowanie jest z treViewItem i na razie nie mam na to wpływu
                    textBox.Visibility = Visibility.Visible;
                    _ = textBox.Focus();                    
                    textBox.SelectAll();
                    //textBox.Select(TabIndex, textBox.Text.Length); // ustawia kursor na końcu tekstu
                    //tu nie wiem czemu nie zanznacza tekstu, tylko ustawia kursor na końcu
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
        }
    }

    /// <summary>Zatwierdza lub anuluje zmianę nazwy katalogu.</summary>
    private void TextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: TreeModel model } textBox) return;
        if (e.Key == Key.Enter)
        {
            // ma odbierać info z MainWindowViewModel i jak jest błąd to go wyświetlić w oknie
            // jeżeli zwróci true to ok a okno wyświetlać po stonie MainWindowViewModel

            if (model.Name != textBox.Text)
            {
                //Debug.WriteLine(" ok - key down text box - enter - rename folder: " + textBox.Text);
                (DataContext as MainWindowViewModel)?.Files.RenameFolder(model, textBox.Text);
            }

            //if (textBox.GetSisTextBlock() is not TextBlock lb) return;
        }
        if ((e.Key == Key.Escape) || (e.Key == Key.Enter))
        {
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            if (textBox.GetSisTextBlock() is not TextBlock lb) return;
            lb.Visibility = System.Windows.Visibility.Visible;
            //Debug.WriteLine("tree model: " + (routed.SelectedItem as TreeModel).Name);// nie ma zaznaczenia
        }
    }

    /// <summary>Przywraca nazwę z modelu po opuszczeniu pola.</summary>
    private void TextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { DataContext: TreeModel model } textBox) return;
        if (textBox.Visibility == Visibility.Visible)//tu zamiast edit sprawdzać czy jest widoczny zamiasr edit, edit wywalić
        {
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            if (textBox.GetSisTextBlock() is not TextBlock lb) return;
            lb.Visibility = System.Windows.Visibility.Visible;
            textBox.Text = model.Name; // reset nazwy do oryginalnej, jeżeli nie zmieniono
        }
    }

    #endregion zdarzenia

    #region Widoki i przyciski główne
    /// <summary>Obsługuje żądanie otwarcia edytora.</summary>
    private readonly PrintOptions printOptions = new();

    private string? SelectedPrintPath() =>
        DataContext is MainWindowViewModel { IsGallery: true, SelectedViewModel: Gallery gallery }
        && gallery.Lista.SelectedItems.Count == 1 ? (gallery.Lista.SelectedItem as Photo)?.Path : null;

    private void PrintImage(object sender, ExecutedRoutedEventArgs e)
    {
        if (SelectedPrintPath() is not string path) return;
        PrintWindow.ShowPreview(this, path, () =>
        {
            using var stream = File.OpenRead(path);
            int orientation = BrokerIni.GetBroker().AutoRotateExif
                ? ExifBlock.Preview(stream, out _)?.Orientation ?? 1 : 1;
            stream.Position = 0;
            return ImageEdits.Orient(ImageReader.Read(stream, path, out _), orientation);
        }, Int32Rect.Empty, printOptions);
    }

    private void EditWindow_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel { IsGallery: true, SelectedViewModel: Gallery gallery } vm ||
            gallery.Lista.SelectedItem is not Photo { Path: string path }) return;

        var editor = new EditWindowViewModel(path);
        var window = new EditWindow { DataContext = editor, Owner = this };
        window.ShowDialog();
        if (editor.IsSaved) vm.RefreshGalleryAfterEdit(path);
    }

    /// <summary>Przekazuje wybraną opcję sortowania do modelu.</summary>
    private void MenuItem_ClickSort(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem MI)
        {
            (DataContext as MainWindowViewModel)?.ApplySort(MI.DataContext);
        }
    }

    /// <summary>Otwiera archiwum lub PDF niezależnie od zaznaczenia w galerii.</summary>
    private void OpenDocumentFile(object sender, ExecutedRoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = Txt.Get("UI.DocOpen"),
            Filter = "ZIP, RAR, 7Z, PDF|" + DocumentSource.Patterns + "|ZIP, RAR, 7Z|*.zip;*.rar;*.7z|PDF|*.pdf"
        };
        if (picker.ShowDialog(this) == true)
            new DocumentWindow(picker.FileName) { Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner }.Show();
    }

    /// <summary>Otwiera wybór katalogu głównego.</summary>
    private void Button_AddFolder(object sender, RoutedEventArgs e)
    {
        var ofd = new OpenFolderDialog();
        bool? result = ofd.ShowDialog();
        if (result == true)
        {
            string path = ofd.FolderName;
            //Debug.WriteLine (path);
            (DataContext as MainWindowViewModel)?.AddRootFolderToTree(path);
        }
    }
    #endregion widoki


    #region Tree DragDrop

    private SidebarItem? highlightedLink;

    private void LibraryLeave(object sender, DragEventArgs e) => Highlight(null);

    private void Highlight(SidebarItem? link)
    {
        if (highlightedLink == link) return;
        if (highlightedLink != null) highlightedLink.DropTarget = false;
        highlightedLink = link;
        if (link != null) link.DropTarget = true;
    }

    /// <summary>Wirtualne gałęzie zapisują wyłącznie oznaczenia, nigdy nie zlecają przeniesienia źródła.</summary>
    private void LibraryDrag(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        bool drop = e.RoutedEvent == DragDrop.PreviewDropEvent;
        if (DataContext is not MainWindowViewModel vm ||
            ShortcutTree.GetItem(e.GetPosition(ShortcutTree))?.DataContext is not SidebarItem { DropScope: { } scope } link ||
            !e.AllowedEffects.HasFlag(DragDropEffects.Copy) ||
            e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
        {
            Highlight(null);
            return;
        }
        var extensions = vm.Files.ImageExtensions;
        bool valid = paths.All(p => extensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase));
        Highlight(valid && !drop ? link : null);
        if (valid && (!drop || paths.All(File.Exists) && vm.Library.AssignDrop(scope, paths)))
            e.Effects = DragDropEffects.Copy;
    }

    /// <summary>Przywraca kolor tekstu węzła po przeciąganiu.</summary>
    private void SetForeground(object sender)
    {
        if ((sender is TreeViewItem treeViewItem) && temp != null)
        {
            treeViewItem.Foreground = temp;
        }
    }

    /// <summary>Usuwa wyróżnienie celu po upuszczeniu.</summary>
    private void TreeViewItem_Drop(object sender, DragEventArgs e)
    {
        CancelExpansion();
        SetForeground(sender);
    }

    

    /// <summary>Wyróżnia cel i planuje rozwinięcie podkatalogów.</summary>
    private void TreeViewItem_DragEnter(object sender, DragEventArgs e)
    {
        if(sender  is TreeViewItem treeViewItem)
        {            
            if (temp == null)
            {
                temp = treeViewItem.Foreground;
            }
            if (DataContext is MainWindowViewModel mv)
            {                
                treeViewItem.Foreground = mv.Preferences.DropCollor;
            }
            TreeModel model = (TreeModel)treeViewItem.DataContext;
            if(model.Children.Count > 0)
            {
                if (dispatcherTimer == null)
                {
                    dispatcherTimer = new System.Windows.Threading.DispatcherTimer();
                    treeViewItemToEx = treeViewItem;
                    dispatcherTimer.Tick += new EventHandler(TreeExpand);                
                    dispatcherTimer.Interval = TimeSpan.FromSeconds(1);//rozwija drzewo po sekundzie
                    dispatcherTimer.Start();
                }
            }
        }
    }

    /// <summary>Rozwija węzeł po upływie czasu oczekiwania.</summary>
    private void TreeExpand(object? sender, EventArgs e)
    {
        if (treeViewItemToEx != null && dispatcherTimer != null)
        {
            treeViewItemToEx.IsExpanded = true;
            CancelExpansion();
        }
    }

    /// <summary>Przywraca wygląd węzła i anuluje opóźnione rozwijanie.</summary>
    private void TreeViewItem_DragLeave(object sender, DragEventArgs e)
    {
        SetForeground(sender);
        CancelExpansion();
    }

    private void CancelExpansion()
    {
        if (treeViewItemToEx == null) return;
        treeViewItemToEx = null;
        dispatcherTimer?.Stop();
        if (dispatcherTimer != null) dispatcherTimer.Tick -= TreeExpand;
        dispatcherTimer = null;
    }

    

    /// <summary>Sprawdza dozwolony sposób upuszczenia nad drzewem.</summary>
    private void TreeView_DragOver(object sender, DragEventArgs e) =>
        GalleryDragDrop.Handle(sender, e);

    /// <summary>Upuszczenie zdjęcia nad drzewem nie jest kliknięciem katalogu.</summary>
    private TreeModel? pressedFolder;

    private void TreePress(object sender, MouseButtonEventArgs e) =>
        pressedFolder = DragGesture<TreeModel>.IsContent(e.OriginalSource) ?
            TreeViewX.GetItem(e.GetPosition(TreeViewX))?.DataContext as TreeModel : null;

    private void TreeRelease(object sender, MouseButtonEventArgs e)
    {
        var folder = pressedFolder;
        pressedFolder = null;
        if (folder != null && TreeViewX.SelectedItem == folder &&
            TreeViewX.GetItem(e.GetPosition(TreeViewX))?.DataContext == folder &&
            DataContext is MainWindowViewModel vm)
            vm.OpenFolderCommand.Execute(folder);
    }

    /// <summary>Przekazuje upuszczone elementy do katalogu pod kursorem.</summary>
    private void TreeView_Drop(object sender, DragEventArgs e)
    {
        pressedFolder = null;
        CancelExpansion();
        if (sender is TreeView tree && tree.GetItem(e.GetPosition(tree)) is TreeViewItem item)
            SetForeground(item);
        GalleryDragDrop.Handle(sender, e, drop: true);
    }
    /// <summary>Przenosi wyłącznie katalog, na którym rozpoczęto gest.</summary>
    private void DragFolder(TreeModel folder)
    {
        pressedFolder = null;
        DragDrop.DoDragDrop(TreeViewX, new DataObject(DataFormats.FileDrop, new[] { folder.Path }),
            DragDropEffects.Copy | DragDropEffects.Move);
    }

    #endregion Tree DragDrop


    #region TreeView

    /// <summary>Zapamiętuje katalog dla poleceń menu kontekstowego.</summary>
    private void TreeViewItem_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        pressedFolder = null;
        menuSelectedItem = (sender as TreeViewItem);
        if (DataContext is MainWindowViewModel vm) vm.Files.MenuTarget = menuSelectedItem?.DataContext as TreeModel;

    }

    #endregion TreeView

    #region Menu Context

    /// <summary>Tworzy podkatalog i planuje edycję jego nazwy.</summary>
    private void MenuItem_AddDir(object sender, RoutedEventArgs e)
    {
    //#pragma warning disable CS8602 // Wyłuskanie odwołania, które może mieć wartość null.
        
        if (menuSelectedItem?.DataContext is TreeModel TM)
        {
            var newItem = ((MainWindowViewModel)this.DataContext).Files.AddFolder(TM);
            if (newItem == null) return;
            if (menuSelectedItem.Items.Count > 0)
            {
                menuSelectedItem.IsExpanded = true;
            }
            //zapewnia czas na utworzenie wszystkich potrzebnych elementów wizualnych
            if (dispatcherTimer == null)
            {
                dispatcherTimer = new System.Windows.Threading.DispatcherTimer();
                dispatcherTimer.Tick += (sender, e) => { TickEvent(sender, e, newItem); };
                dispatcherTimer.Interval = TimeSpan.FromMilliseconds(50);
                dispatcherTimer.Start();
            }
        }
    //#pragma warning restore CS8602 // Wyłuskanie odwołania, które może mieć wartość null.        
    }


    /// <summary>Po utworzeniu kontenera węzła włącza edycję nazwy.</summary>
    private void TickEvent(object? sender, EventArgs e, TreeModel newItem)
    {
        if (dispatcherTimer != null)
        {            
            dispatcherTimer.Stop();
            dispatcherTimer = null;            
        }
        if (menuSelectedItem?.ItemContainerGenerator.ContainerFromItem(newItem) is TreeViewItem tvi)
        {                            
            if (tvi.FindTextBox() is TextBox textBox)TextBoxActivate(textBox);
        }
    }
    
    /// <summary>Włącza edycję nazwy katalogu z menu kontekstowego.</summary>
    private void MenuItem_Rename(object sender, RoutedEventArgs e)
    {
        if (menuSelectedItem != null)
        {
            var t = menuSelectedItem.FindTextBox();
            if (t is TextBox x) TextBoxActivate(x);
            menuSelectedItem = null;
        }
    }

    /// <summary>Ustawia katalog docelowy i sprawdza zawartość schowka.</summary>
    private void MenuItem_Paste(object sender, RoutedEventArgs e)
    {
        //czy to da się zastąpić komendą w mv? na przykład PreviewMouseRightButtonDown
        if (DataContext is MainWindowViewModel vm) vm.Files.MenuTarget = menuSelectedItem?.DataContext as TreeModel;
        (DataContext as MainWindowViewModel)?.Files.RefreshClipboard();
    }

    #endregion Menu Context

    #region EndGame



    #endregion

}
