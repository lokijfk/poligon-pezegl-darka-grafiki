using System.Windows.Controls;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.ViewModel;


namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>
/// Logika interakcji dla klasy Settings.xaml
/// </summary>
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
    public Settings()
    {
        InitializeComponent();
    }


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

    private void Button_Click_ExcludeFolder(object sender, System.Windows.RoutedEventArgs e)
    {
        //do zmiany !! 
        var ofd = new OpenFolderDialog();
        _ = ofd.ShowDialog();
        string path = ofd.FolderName;
        //Debug.WriteLine (path);
        (DataContext as MainWindowViewModel)?.AddRootFolderToTree(path);
    }

    private void Expander_Expanded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not Expander current) return;
        foreach (var other in kontener.Children.OfType<Expander>())
            if (other != current) other.IsExpanded = false;
    }

    private void Button_Click_Usun(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Model.TreeModel folder } && DataContext is MainWindowViewModel vm)
            vm.RemoveFolder(folder.Path);
    }

    private void Button_Click_UsunD(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: string path } && DataContext is MainWindowViewModel vm)
            vm.RemoveFolder(path);
    }

    private void DList_DragEnter(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = System.Windows.DragDropEffects.Copy;
    }

    private void UserControl_Loaded(object sender, System.Windows.RoutedEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.Preferences.RefreshCommandsCommand.Execute(this);
    }
}
