using poligon_pezeglądarka_grafiki.View.Control;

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
    /// <summary>Sygnalizuje upływ czasu wymaganego do rozpoczęcia przeciągania.</summary>
    private bool TimerTest = false;

    #endregion Zmienne prywatne

    /// <summary>Inicjuje elementy głównego okna.</summary>
    public MainWindow()
    {
        InitializeComponent();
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
    private void EditWindow_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm ||
            vm.Photos.FirstOrDefault(p => p.IsSelected)?.Path is not string path) return;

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
            dispatcherTimer.Stop();
            dispatcherTimer.Tick -= TreeExpand;
            dispatcherTimer = null;
            treeViewItemToEx = null;
        }
    }

    /// <summary>Przywraca wygląd węzła i anuluje opóźnione rozwijanie.</summary>
    private void TreeViewItem_DragLeave(object sender, DragEventArgs e)
    {
        SetForeground(sender);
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
        pressedFolder = TreeViewX.GetItem(e.GetPosition(TreeViewX))?.DataContext as TreeModel;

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
        if (sender is TreeView tree && tree.GetItem(e.GetPosition(tree)) is TreeViewItem item)
            SetForeground(item);
        GalleryDragDrop.Handle(sender, e, drop: true);
    }
    /// <summary>Rozpoczyna przeciąganie zaznaczonego katalogu po przytrzymaniu przycisku.</summary>
    private void TreeView_MouseMove(object sender, MouseEventArgs e)
    {        
        try
        {
            if (e.LeftButton == MouseButtonState.Pressed && TimerTest)
            {
                TimerTest = false;
                if (sender is TreeView treeView)
                {   
                    var item = treeView.GetItem(e.GetPosition(treeView));
                    TreeModel? dc = treeView.SelectedItem as TreeModel;
                    string[] paths;
                    if ((dc != null) && (item != null))
                    {
                        paths = [dc.Path];
                        pressedFolder = null;
                        var effect = DragDrop.DoDragDrop(item, new DataObject(DataFormats.FileDrop, paths),
                          DragDropEffects.Copy | DragDropEffects.Move);
                    }
                    if ((dc != null) && (item == null))
                    {
                        Debug.WriteLine("TreeView_MouseMove - brak itemu do przeciągnięcia");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"{ex.Message}");
        }
    }

    /// <summary>Rozpoczyna pomiar czasu przytrzymania myszy.</summary>
    private void TreeViewItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {        
        if((sender is TreeViewItem item) &&(e.LeftButton == MouseButtonState.Pressed))
        {                       
            if (dispatcherTimer == null)
            {
                //dispatcherTimerPMLBD = new System.Windows.Threading.DispatcherTimer();
                dispatcherTimer = new System.Windows.Threading.DispatcherTimer();
                //treeViewItemToPMLBD = item; 
                dispatcherTimer.Tick += new EventHandler(mouseDownX);
                dispatcherTimer.Interval = TimeSpan.FromMilliseconds(500);
                dispatcherTimer.Start();
            }
        }
    }

    /// <summary>Zatrzymuje odmierzanie czasu przytrzymania.</summary>
    private void StopTimer()
    {
        if (dispatcherTimer != null)
        {
            TimerTest = true;
            dispatcherTimer.Stop();
            dispatcherTimer.Tick -= mouseDownX;
            dispatcherTimer = null;
        }
    }


    /// <summary>Zezwala na przeciąganie po upływie wymaganego czasu.</summary>
    private void mouseDownX(object? sender, EventArgs e)
    {
        StopTimer();
    }
    
    /// <summary>Kończy obsługę przytrzymania lewego przycisku.</summary>
    private void TreeViewItem_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        StopTimer();
        SetForeground(sender);
    }

    #endregion Tree DragDrop


    #region TreeView

    /// <summary>Zapamiętuje katalog dla poleceń menu kontekstowego.</summary>
    private void TreeViewItem_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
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
