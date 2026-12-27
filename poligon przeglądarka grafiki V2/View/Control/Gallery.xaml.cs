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
    public Gallery()
    {
        InitializeComponent();
        //_vm = (DataContext as MainWindowViewModel);// (MainWindowViewModel)this.DataContext;
    }

    #region TextBox events
    //tu gdzieś jest błąd który powoduje że po powrocie do textblock obrazy nie wyświetlają się na pełnym ekranie
    /// <summary>Obsługuje zatwierdzanie nazwy klawiszem Enter i anulowanie klawiszem Escape.</summary>
    private void TextBox_KeyDown(object sender, KeyEventArgs e)
    {
        //Debug.WriteLine(" ok - key down text box");    
        if (e.Key == Key.Enter)
        {
            if (sender is not TextBox { DataContext: Photo model } textBox) return;
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            if (textBox.GetSisTextBlock() is not TextBlock lb) return;
            lb.Visibility = System.Windows.Visibility.Visible;
            edit = false;
            if (model.Name != textBox.Text)
                (DataContext as MainWindowViewModel)?.Files.RenameFile(model, textBox.Text);
            e.Handled = true;

        }
        else if (e.Key == Key.Escape)
        {
            if (sender is not TextBox { DataContext: Photo model } textBox) return;
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            if (textBox.GetSisTextBlock() is not TextBlock lb) return;
            lb.Visibility = System.Windows.Visibility.Visible;
            edit = false;
            e.Handled = true;
        }
        if (edit)
        {
            e.Handled = true;
        }
    }


    /// <summary>Przywraca nazwę zdjęcia po opuszczeniu edytora bez zatwierdzenia.</summary>
    private void TextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { DataContext: Photo model } textBox) return;
        if (textBox.Visibility == Visibility.Visible)//tu zamiast edit sprawdzać czy jest widoczny zamiasr edit, edit wywalić
        {
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            if (textBox.GetSisTextBlock() is not TextBlock lb) return;
            lb.Visibility = System.Windows.Visibility.Visible;
            textBox.Text = model.Name; // reset nazwy do oryginalnej, jeżeli nie zmieniono
            edit = false;
        }
    }


    /// <summary>Włącza edycję nazwy i ustawia fokus w polu tekstowym.</summary>
    private void TextBoxActivate(TextBox textBox)
    {
        //Debug.WriteLine("TextBoxActivate");
        if (textBox != null)
        {
            //Debug.WriteLine("if TextBoxActivate - textBox != null");
            if (textBox.GetSisTextBlock() is not TextBlock textBlock) return;
            if (textBlock != null)
            {
                //Debug.WriteLine("TextBoxActivate - textBlock != null");
                textBlock.Visibility = Visibility.Collapsed;
                textBox.Visibility = Visibility.Visible;
                if (textBox.IsVisible)
                {
                    //Debug.WriteLine("TextBoxActivate - textBox.IsVisible");
                    _ = textBox.Focus();
                    if (textBox.IsFocused)
                    {
                        //Debug.WriteLine("TextBoxActivate - textBox.IsFocused");
                        textBox.Select(0, textBox.Text.Length - 4); // ustawia kursor na końcu tekstu
                    }
                }
            }
            else
            {
                edit = false;
                //Debug.WriteLine("TextBoxActivate - textBlock == null");
            }
        }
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
        if (sender is ListBox list)
        {
            if ((!edit) && (list.SelectionMode == SelectionMode.Single))
            {
                if (list.SelectedItem is Photo ph)
                {
                    var listitem = list.GetListBoxItem(e.GetPosition(list));
                    if (e.OriginalSource.GetType().Name == "Image")
                    {

                        if (listitem != null && ph == listitem.DataContext)
                        {

                            ViewSelectedImage(list, ph);
                        }
                    }
                    else if (e.OriginalSource.GetType().Name == "TextBlock")
                    {
                        if (listitem.FindTextBox() is TextBox textBox)
                            TextBoxActivate(textBox);
                    }
                    //Debug.WriteLine("orginal source: " + e.OriginalSource.GetType().Name);
                }
            }
        }
    }

    // Zmiana przekazania kolekcji Photos do ViewWindowViewModel - przypisz do zmiennej przed przekazaniem
    /// <summary>Otwiera okno podglądu z bieżącą kolekcją i indeksem zdjęcia.</summary>
    private void ViewSelectedImage(ListBox List, Photo ph)
    {
        int curentIndex = 0;
        var _vm = DataContext as MainWindowViewModel;
        if (ph != null && _vm != null && _vm.Photos != null)
        {
            var index = _vm.Photos.IndexOf(ph);
            var photos = _vm.Photos; // przypisz do zmiennej, aby spełnić wymagania ref readonly
            ViewWindow viewWindow = new()
            {
                DataContext = new ViewWindowViewModel(index, in photos) // <-- poprawka: dodaj "in"
            };
            viewWindow.Owner = Window.GetWindow(this);
            _ = viewWindow.ShowDialog();
            _ = viewWindow.Activate();
            var viewWindowViewModel = viewWindow.DataContext as ViewWindowViewModel;
            if (viewWindowViewModel != null)
            {
                curentIndex = viewWindowViewModel.currentImageIndex;
                if (curentIndex >= 0)
                {
                    List.SelectedIndex = curentIndex;
                    List.ScrollIntoView(List.SelectedItem);
                }
            }
        }
    }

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

    /// <summary>Dobiera tryb zaznaczania zdjęć do wciśniętych klawiszy Ctrl i Shift.</summary>
    private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        //trzeba to zmienić bo generuje problemy i błędy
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
            if (sender is ListBox lisBox)
            {
                if (lisBox.SelectedItems.Count <= 1)
                {
                    Lista.SelectionMode = SelectionMode.Single;
                }
            }
        }
    }
    /// <summary>Przywraca wybór pojedynczego zdjęcia po zwolnieniu przycisku bez Ctrl i Shift.</summary>
    private void ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        //Debug.WriteLine("preview mouse left button up");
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

    /// <summary>Przekazuje ruch myszy do wspólnej obsługi przeciągania.</summary>
    private void ListBox_MouseMove(object sender, MouseEventArgs e) => GalleryDragDrop.Start(sender, e);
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
