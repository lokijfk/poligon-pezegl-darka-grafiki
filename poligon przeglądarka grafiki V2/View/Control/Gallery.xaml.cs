using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.ext;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;




namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Galeria ze stronicowaniem i wirtualizacją miniatur.</summary>
public partial class Gallery : UserControl
{
    /*NOTATKI
     * dodać obsługę klawiszy np: enter przy zaznaczonych elementach do otwierania okna podglądu
     * delete i shift+delete, 
     * 
     * 
     * 
     * 
     */
    /// <summary>Określa, czy trwa edycja nazwy.</summary>
    public bool edit = false;
    /// <summary>Element wskazany przed otwarciem menu kontekstowego.</summary>
    private ListBoxItem? selectedItem = null;
    //private MainWindowViewModel _vm;// = new MainWindowViewModel();


    /// <summary>Inicjuje kontrolki galerii.</summary>
    public Gallery() : this(false) { }

    internal Gallery(bool details)
    {
        InitializeComponent();
        if (details)
        {
            Lista.ItemTemplate = (DataTemplate)Resources["FileRow"];
            ListHeader.Visibility = Visibility.Visible;
            SetupColumns();
            EnableRowEditing();
        }
        else EnableMarquee();
        Lista.SelectionChanged += UpdateSummary;
        GalleryDragDrop.Attach(Lista);
        LibraryTools.AttachMenu(Lista);
        //_vm = (DataContext as MainWindowViewModel);// (MainWindowViewModel)this.DataContext;
    }

    #region TextBox events
    /// <summary>Enter zapisuje nazwę, Escape przywraca poprzednią.</summary>
    private void TextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape) || sender is not TextBox { DataContext: Photo photo } box) return;
        e.Handled = true;
        string name = box.Text;
        EndEditing(box);
        Lista.Focus();
        if (e.Key == Key.Enter && name != photo.Name)
            (DataContext as MainWindowViewModel)?.Files.RenameFile(photo, name);
    }

    private void TextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { Visibility: Visibility.Visible } box) EndEditing(box);
    }

    private void EndEditing(TextBox box)
    {
        edit = false;
        box.Visibility = Visibility.Collapsed;
        if (box.GetSisTextBlock() is TextBlock caption) caption.Visibility = Visibility.Visible;
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
    }

    /// <summary>Zaznacza samą nazwę, niezależnie od długości rozszerzenia.</summary>
    private void TextBoxActivate(TextBox textBox)
    {
        if (textBox.GetSisTextBlock() is not TextBlock caption) return;
        caption.Visibility = Visibility.Collapsed;
        textBox.Visibility = Visibility.Visible;
        edit = textBox.Focus();
        if (edit) textBox.Select(0, Path.GetFileNameWithoutExtension(textBox.Text).Length);
        else EndEditing(textBox);
    }


    #endregion TextBox events

    #region menuitems
    // obsługa menu kontekstowego



    /// <summary>Rozpoczyna zmianę nazwy zdjęcia wskazanego w menu.</summary>
    private void MenuItem_Rename(object sender, RoutedEventArgs e)
    {
        //Debug.WriteLine("klik menu: "+ (selectedItem.DataContext as Photo).Name);
        if (selectedItem != null)
        {
            edit = true;
            var textBox = selectedItem.FindTextBox();
            selectedItem = null;
            if (textBox != null) TextBoxActivate(textBox);
        }
    }


    #endregion

    #region ListBox & ListBoxItem events
    /// <summary>Otwiera podgląd zdjęcia lub edytor nazwy zależnie od klikniętego elementu.</summary>
    private void ListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (edit || e.ChangedButton != MouseButton.Left || Keyboard.Modifiers != ModifierKeys.None ||
            Lista.GetListBoxItem(e.GetPosition(Lista))?.DataContext is not Photo photo) return;
        e.Handled = true;
        ViewSelectedImage(Lista, photo);
    }

    /// <summary>Otwiera podgląd ze wspólną kolejką galerii i przywraca zaznaczenie.</summary>
    private static void ViewSelectedImage(ListBox list, Photo photo) => ViewWindow.Open(list, photo);
    /// <summary>Przygotowuje menu kontekstowe dla klikniętej miniatury.</summary>
    private void ListBoxItem_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        selectedItem = sender as ListBoxItem;
        if (Lista.SelectedItems.Count > 1)
        {
            //Debug.WriteLine("więcej niż jeden element zaznaczony");
            Lista.SelectionMode = SelectionMode.Extended;
        }
        (DataContext as MainWindowViewModel)?.Files.RefreshClipboard();
    }

    /// <summary>Odświeża dostępność wklejania przed otwarciem menu listy.</summary>
    private void ListBox_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.Files.RefreshClipboard();

    }

    /*private void ListBoxItem_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Debug.WriteLine("kliknięto element listy");


        ListBoxItem item = sender as ListBoxItem;
        if (item != null)
        {
            // Anuluj zaznaczenie elementu
            item.IsSelected = false;
            e.Handled = true; // Zapobiega dalszemu przetwarzaniu zdarzenia
        }
    }

    private void ListBoxItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        //Debug.WriteLine("preview kliknięto element listy");

        selectedItem = sender as ListBoxItem;
        Debug.WriteLine("listboxitem preview");
        
    }*/

    private Photo? groupClick;

    /// <summary>Dobiera tryb zaznaczania zdjęć do wciśniętych klawiszy Ctrl i Shift.</summary>
    private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        groupClick = null;
        if (TryStartMarquee(e)) return;
        //Debug.WriteLine("preview mouse left button down");
        if ((Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl)))
        //&& ((Lista.SelectionMode != SelectionMode.Single)||(Lista.SelectionMode != SelectionMode.Extended)))
        {
            //Debug.WriteLine("ctrl wciśnięty");
            Lista.SelectionMode = SelectionMode.Multiple;
        }
        else if ((Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift)))
        {
            //Debug.WriteLine("shift wciśnięty");
            Lista.SelectionMode = SelectionMode.Extended;
        }
        else
        {
            // Zachowaj grupę do rozpoczęcia przeciągania albo puszczenia przycisku.
            if (Lista.SelectedItems.Count > 1 && DragGesture<Photo>.IsContent(e.OriginalSource) &&
                Lista.GetListBoxItem(e.GetPosition(Lista)) is { IsSelected: true, DataContext: Photo photo })
            {
                groupClick = photo;
                e.Handled = true;
                return;
            }
            Lista.SelectionMode = SelectionMode.Single;
        }
    }
    /// <summary>Przywraca wybór pojedynczego zdjęcia po zwolnieniu przycisku bez Ctrl i Shift.</summary>
    private void ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (groupClick is Photo photo)
        {
            groupClick = null;
            if (Lista.GetListBoxItem(e.GetPosition(Lista)) is { } item && item.DataContext == photo)
            {
                Lista.SelectedItem = photo;
                Lista.SelectionMode = SelectionMode.Single;
                item.Focus();
            }
            return;
        }
        if (marquee != null)
        {
            FinishMarquee();
            e.Handled = true;
            return;
        }
        if (!Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.RightCtrl) && !Keyboard.IsKeyDown(Key.LeftShift) && !Keyboard.IsKeyDown(Key.RightShift))
        {
            Lista.SelectionMode = SelectionMode.Single;
        }
    }

    /// <summary>Czyści zaznaczenie po kliknięciu w tło listy.</summary>
    private void ListBox_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        //uruchamia się jak klikamy poza elementami listy ale na liście
        if ((Lista.SelectionMode == SelectionMode.Multiple) || (Lista.SelectionMode == SelectionMode.Extended))
        {
            //Debug.WriteLine("klik poza elementami listy, czyszczenie zaznaczenia");
            Lista.SelectedItems.Clear();
        }

        Lista.SelectionMode = SelectionMode.Single;
        Lista.SelectedItem = null;
        if (edit)
        {
            edit = false;
            _ = Lista.Focus();
        }
        //Debug.WriteLine("lista");
    }

    // Poprawka dla IDE0019 i CS8600 w metodzie ListBox_KeyDown


    /// <summary>Otwiera podgląd pojedynczo zaznaczonego zdjęcia klawiszem Enter poza trybem edycji.</summary>
    private void ListBox_KeyDown(object sender, KeyEventArgs e)
    {
        //Debug.WriteLine("naciśnięto klawisz w ListBox: " + e.Key.ToString());
        //to omija InputBindings tam mam problem z tym bo to jest wywoływane tylko po stronie interfejsu
        // i nie ma nic wspólnego z danymi, no oprócz elementu wybranego
        if ((e.Key == Key.Enter) && (edit == false))
        {
            if (sender is ListBox list)
            {
                if ((!edit) && (list.SelectionMode == SelectionMode.Single))
                {
                    if (list.SelectedItem is Photo ph)
                    {
                        ViewSelectedImage(list, ph);
                    }
                }
                //tu dodać jeszcze tryb z zaznaczonymi wieloma obrazami
            }
        }

    }

    #endregion ListBox & ListBoxItem events

    /// <summary>Sprawdza dane przy wejściu kursora nad galerię.</summary>
    private void ListBox_DragEnter(object sender, DragEventArgs e) => GalleryDragDrop.Handle(sender, e);
    /// <summary>Aktualizuje dozwoloną operację podczas przeciągania.</summary>
    private void ListBox_DragOver(object sender, DragEventArgs e) => GalleryDragDrop.Handle(sender, e);
    /// <summary>Przekazuje upuszczone zdjęcia do wybranego katalogu.</summary>
    private void ListBox_Drop(object sender, DragEventArgs e) => GalleryDragDrop.Handle(sender, e, drop: true);

    /// <summary>Zleca następną stronę po przewinięciu w dół co najmniej 75% dostępnego zakresu.</summary>
    private async void Lista_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || vm.Lock == Marker.End) return;
        double range = e.ExtentHeight - e.ViewportHeight;
        if (range <= 0 || e.VerticalChange <= 0) return;
        double progress = e.VerticalOffset / range;
        if (progress < 0.75) return;
        // ScrollToEnd używa nieskończonego przesunięcia. Zachowaj bieżącą pozycję
        // zamiast przeskakiwać na koniec po dołożeniu następnej strony.
        if (e.OriginalSource is ScrollViewer viewer && progress >= 0.999)
            viewer.ScrollToVerticalOffset(e.VerticalOffset);
        if (vm.Lock == Marker.Unlock) await vm.LoadPartFileList();
    }
}
