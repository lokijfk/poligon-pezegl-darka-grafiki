using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;
using poligon_pezeglądarka_grafiki.Model;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Udostępnia wybór katalogów i plików do filtrów przeglądania.</summary>
public partial class Settings : UserControl
{
    /// <summary>Inicjuje panel ustawień.</summary>
    public Settings() => InitializeComponent();

    /// <summary>Przywraca zapisaną liczbę po opuszczeniu pustego lub nieprawidłowego pola.</summary>
    private void NormalizeTransferThreshold(object sender, RoutedEventArgs e) =>
        TransferThreshold.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();

    /// <summary>Po rozwinięciu sekcji zamyka pozostałe sekcje tego samego panelu.</summary>
    private void SectionExpanded(object sender, RoutedEventArgs e)
    {
        if (sender != e.OriginalSource) return;
        if (sender == AboutPanel && DataContext is MainWindowViewModel ownerModel)
            ownerModel.Preferences.LoadNoticesCommand.Execute(null);
        if (sender == CachePanel && DataContext is MainWindowViewModel vm)
            _ = vm.Preferences.RefreshCacheAsync();
        foreach (var section in Sections.Children.OfType<Expander>())
            if (section != sender) section.IsExpanded = false;
    }

    private Window? owner;

    /// <summary>Po zmianach w aplikacji Ustawienia odczytuje ponownie decyzje powłoki Windows.</summary>
    private async void LoadFormats(object? sender, EventArgs e)
    {
        if (AssociationPanel.IsExpanded && IsLoaded && DataContext is MainWindowViewModel vm)
            await vm.Preferences.Associations.LoadAsync();
    }

    private void UserControl_Unloaded(object sender, RoutedEventArgs e)
    {
        if (owner != null) owner.Activated -= LoadFormats;
        owner = null;
    }

    /// <summary>Dodaje katalog do listy źródeł dopiero po zatwierdzeniu wyboru.</summary>
    private void AddRoot(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Txt.Get("Message.AddFolderToBrowse") };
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
        var dialog = new OpenFolderDialog { Title = Txt.Get("Message.ExcludeFoldersFromBrowsing"), Multiselect = true };
        if (DataContext is MainWindowViewModel vm && dialog.ShowDialog() == true)
            vm.Preferences.Exclude(dialog.FolderNames, true);
    }

    /// <summary>Dodaje pojedyncze pliki do roboczej listy wykluczeń.</summary>
    private void ExcludeFiles(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = Txt.Get("Message.ExcludeFilesFromBrowsing"), Multiselect = true };
        if (DataContext is MainWindowViewModel vm && dialog.ShowDialog() == true)
            vm.Preferences.Exclude(dialog.FileNames, false);
    }

    /// <summary>Odświeża dostępność instalacji po otwarciu widoku.</summary>
    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        vm.Preferences.RefreshCommandsCommand.Execute(null);
        owner = Window.GetWindow(this);
        if (owner != null) owner.Activated += LoadFormats;
        if (vm.Preferences.OpenAssociations) ShowAssociations();
        else if (AssociationPanel.IsExpanded) LoadFormats(this, e);
    }

    /// <summary>Wyświetla możliwości odczytu i edytuje ten sam filtr co pole tekstowe.</summary>
    private void ShowCodecs(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || sender != e.OriginalSource) return;
        CodecsList.Children.Clear();
        DecoderStatus.Text = "";
        try
        {
            var names = string.IsNullOrWhiteSpace(vm.Preferences.ExtensionText) ? new List<string>() :
                BrowsingFilter.NormalizeExtensions(vm.Preferences.ExtensionText).Split(',').ToList();
            foreach (string ext in ImageAssociations.Extensions)
            {
                string reader = ImageReader.ReaderName(ext);
                string features = ext switch
                {
                    ".jpg" or ".jpeg" => " ✎",
                    ".png" => " ▶ ✎",
                    ".apng" or ".webp" or ".gif" => " ▶",
                    ".tif" or ".tiff" => " ▤",
                    _ => ""
                };
                var label = new TextBlock { Text = $"{ext}  ·  {reader}{features}", TextWrapping = TextWrapping.Wrap };
                var box = new CheckBox { Content = label, Width = 260, IsChecked = names.Contains(ext) };
                box.Click += (_, _) =>
                {
                    if (box.IsChecked == true) names.Add(ext);
                    else names.Remove(ext);
                    vm.Preferences.ExtensionText = string.Join(",", names);
                };
                CodecsList.Children.Add(box);
            }
        }
        catch (Exception ex) { DecoderStatus.Text = ex.Message; }
    }

    private void OpenCodec(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string id } || id is not ("9nctdw2w1bh8" or "9pmmsr1cgpwg" or "9nmzlz57r3t7")) return;
        try { Process.Start(new ProcessStartInfo("https://apps.microsoft.com/detail/" + id) { UseShellExecute = true }); }
        catch (Exception ex) { DecoderStatus.Text = ex.Message; }
    }

    internal void ShowAssociations()
    {
        if (DataContext is MainWindowViewModel vm) vm.Preferences.OpenAssociations = false;
        AssociationPanel.IsExpanded = true;
        Dispatcher.InvokeAsync(() => AssociationPanel.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
    }
}
