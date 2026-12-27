using System.Windows.Controls;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.ViewModel;


namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Panel konfiguracji aplikacji i listy przeglądanych katalogów.</summary>
public partial class Settings : UserControl
{

    /*
     * dodać skojażenie plików z programem
     * dodać instalowanie w folderze - w folderze osobowym urzytkownika - nie tyle instalator co kopiowanie do katalogu
     * dodać skrót na pulpicie do niego
     * dodać deinstalator
     * dodać przechowywanie miniatur na dysku
     * dodać opcje czyszczenia miniatur
     * dodać opcje aktualizacji programu z aktualnego uruchomionego
     */
    /// <summary>Inicjuje kontrolki panelu.</summary>
    public Settings()
    {
        InitializeComponent();
    }


    /// <summary>Otwiera selektor folderu i dodaje wybrany katalog do drzewa.</summary>
    private void Button_Click_AddFolder(object sender, System.Windows.RoutedEventArgs e)
    {
        var ofd = new OpenFolderDialog();
        _ = ofd.ShowDialog();
        string path = ofd.FolderName;
        //Debug.WriteLine (path);
        (DataContext as MainWindowViewModel)?.AddRootFolderToTree(path);
        /*if ((this.DataContext as MainWindowViewModel).AddFolder(path))
        {
            LList.UpdateLayout();
            Debug.WriteLine("update");
        }*/

    }

    /// <summary>Otwiera selektor dla sekcji wykluczeń. Obecnie przekazuje wybór do listy korzeni.</summary>
    private void Button_Click_ExcludeFolder(object sender, System.Windows.RoutedEventArgs e)
    {
        //do zmiany !! 
        var ofd = new OpenFolderDialog();
        _ = ofd.ShowDialog();
        string path = ofd.FolderName;
        //Debug.WriteLine (path);
        (DataContext as MainWindowViewModel)?.AddRootFolderToTree(path);
    }

    /// <summary>Po rozwinięciu sekcji zamyka pozostałe sekcje panelu.</summary>
    private void Expander_Expanded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not Expander current) return;
        foreach (var other in kontener.Children.OfType<Expander>())
            if (other != current) other.IsExpanded = false;
    }

    /// <summary>Usuwa powiązany katalog z listy korzeni bez kasowania plików.</summary>
    private void Button_Click_Usun(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Model.TreeModel folder } && DataContext is MainWindowViewModel vm)
            vm.RemoveFolder(folder.Path);
    }

    /// <summary>Przekazuje tekstową ścieżkę z drugiej listy do usunięcia z drzewa.</summary>
    private void Button_Click_UsunD(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: string path } && DataContext is MainWindowViewModel vm)
            vm.RemoveFolder(path);
    }

    /// <summary>Obsługuje wejście przeciąganego elementu nad listę katalogów.</summary>
    private void DList_DragEnter(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = System.Windows.DragDropEffects.Copy;
    }

    /// <summary>Odświeża dostępność poleceń instalacji po otwarciu ustawień.</summary>
    private void UserControl_Loaded(object sender, System.Windows.RoutedEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.Preferences.RefreshCommandsCommand.Execute(this);
    }
}
