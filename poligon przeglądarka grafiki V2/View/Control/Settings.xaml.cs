using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Controls;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Udostępnia wybór katalogów i plików do filtrów przeglądania.</summary>
public partial class Settings : UserControl
{
    /// <summary>Inicjuje panel ustawień.</summary>
    public Settings() => InitializeComponent();

    /// <summary>Dodaje katalog do listy źródeł dopiero po zatwierdzeniu wyboru.</summary>
    private void AddRoot(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Dodaj katalog do przeglądania" };
        if (DataContext is MainWindowViewModel vm && dialog.ShowDialog() == true)
            vm.AddRootFolderToTree(dialog.FolderName);
    }

    /// <summary>Usuwa katalog z listy źródeł bez usuwania zawartości.</summary>
    private void RemoveRoot(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: string path } && DataContext is MainWindowViewModel vm)
            vm.RemoveFolder(path);
    }

    /// <summary>Dodaje katalogi do roboczej listy wykluczeń.</summary>
    private void ExcludeFolders(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Wyklucz katalogi z przeglądania", Multiselect = true };
        if (DataContext is MainWindowViewModel vm && dialog.ShowDialog() == true)
            vm.Preferences.Exclude(dialog.FolderNames, true);
    }

    /// <summary>Dodaje pojedyncze pliki do roboczej listy wykluczeń.</summary>
    private void ExcludeFiles(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Wyklucz pliki z przeglądania", Multiselect = true };
        if (DataContext is MainWindowViewModel vm && dialog.ShowDialog() == true)
            vm.Preferences.Exclude(dialog.FileNames, false);
    }

    /// <summary>Odświeża dostępność instalacji po otwarciu widoku.</summary>
    private void UserControl_Loaded(object sender, RoutedEventArgs e) =>
        (DataContext as MainWindowViewModel)?.Preferences.RefreshCommandsCommand.Execute(null);
}
