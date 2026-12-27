using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.ext;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;




namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>
/// Logika interakcji dla klasy Gallery.xaml
/// </summary>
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
    public bool edit = false;
    private ListBoxItem? selectedItem = null;
    //private MainWindowViewModel _vm;// = new MainWindowViewModel();


    public Gallery()
    {
        InitializeComponent();
        //_vm = (DataContext as MainWindowViewModel);// (MainWindowViewModel)this.DataContext;
    }

    #region TextBox events
    //tu gdzieś jest błąd który powoduje że po powrocie do textblock obrazy nie wyświetlają się na pełnym ekranie
    private void TextBox_KeyDown(object sender, KeyEventArgs e)
    {
        //Debug.WriteLine(" ok - key down text box");    
        if (e.Key == Key.Enter)
        {
            TextBox textBox = sender as TextBox;
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            TextBlock lb = textBox.GetSisTextBlock();//GetChildrenTBO(textBox.GetParentAsGrid());
            lb.Visibility = System.Windows.Visibility.Visible;
            edit = false;
            if ((textBox.DataContext as Photo).Name != textBox.Text)
                (DataContext as MainWindowViewModel)?.Files.RenameFile(textBox.DataContext as Photo, textBox.Text);
            e.Handled = true;

        }
        else if (e.Key == Key.Escape)
        {
            TextBox textBox = sender as TextBox;
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            TextBlock lb = textBox.GetSisTextBlock();//GetChildrenTBO(textBox.GetParentAsGrid());
            lb.Visibility = System.Windows.Visibility.Visible;
            edit = false;
            e.Handled = true;
        }
        if (edit)
        {
            e.Handled = true;
        }
    }


    private void TextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        TextBox textBox = sender as TextBox;
        if (textBox.Visibility == Visibility.Visible)//tu zamiast edit sprawdzać czy jest widoczny zamiasr edit, edit wywalić
        {
            textBox.Visibility = System.Windows.Visibility.Collapsed;
            TextBlock lb = textBox.GetSisTextBlock();
            lb.Visibility = System.Windows.Visibility.Visible;
            textBox.Text = (textBox.DataContext as Photo).Name; // reset nazwy do oryginalnej, jeżeli nie zmieniono
            edit = false;
        }
    }


    private void TextBoxActivate(TextBox textBox)
    {
        //Debug.WriteLine("TextBoxActivate");
        if (textBox != null)
        {
            //Debug.WriteLine("if TextBoxActivate - textBox != null");
            TextBlock textBlock = textBox.GetSisTextBlock();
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



    private void MenuItem_Rename(object sender, RoutedEventArgs e)
    {
        //Debug.WriteLine("klik menu: "+ (selectedItem.DataContext as Photo).Name);
        if (selectedItem != null)
        {
            edit = true;
            TextBox textBox = (selectedItem as DependencyObject).GetCHildTextBox() as TextBox;
            selectedItem = null;
            if (textBox != null) TextBoxActivate(textBox);
        }
    }


    #endregion

    #region ListBox & ListBoxItem events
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
                        TextBox textBox = (TextBox)listitem.GetCHildTextBox();
                        if (textBox != null)
                            TextBoxActivate(textBox);
                    }
                    //Debug.WriteLine("orginal source: " + e.OriginalSource.GetType().Name);
                }
            }
        }
    }

    // Zmiana przekazania kolekcji Photos do ViewWindowViewModel - przypisz do zmiennej przed przekazaniem
    /// <summary>
    /// wyświetla wybrane image na pełnym oknie
    /// </summary>
    /// <param name="List"></param>
    /// <param name="ph"></param>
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
    private void ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        //Debug.WriteLine("preview mouse left button up");
        if (!Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.RightCtrl) && !Keyboard.IsKeyDown(Key.LeftShift) && !Keyboard.IsKeyDown(Key.RightShift))
        {
            Lista.SelectionMode = SelectionMode.Single;
        }
    }

    /// <summary>
    /// uruchamiane się jak klikamy poza elementami listy ale na liście
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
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

    private void ListBox_MouseMove(object sender, MouseEventArgs e) => GalleryDragDrop.Start(sender, e);
    private void ListBox_DragEnter(object sender, DragEventArgs e) => GalleryDragDrop.Handle(sender, e);
    private void ListBox_DragOver(object sender, DragEventArgs e) => GalleryDragDrop.Handle(sender, e);
    private void ListBox_Drop(object sender, DragEventArgs e) => GalleryDragDrop.Handle(sender, e, drop: true);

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
