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
        foreach (var section in Sections.Children.OfType<Expander>())
            if (section != sender) section.IsExpanded = false;
    }

    /// <summary>Rejestracja dla bieżącego użytkownika.</summary>
    private readonly ImageAssociations associations = new(Registry.CurrentUser, Registry.ClassesRoot);

    /// <summary>Odczytuje stan skojarzeń i poprzednie identyfikatory aplikacji.</summary>
    private void LoadFormats(object sender, RoutedEventArgs e)
    {
        FormatList.Children.Clear();
        ApplyFormats.IsEnabled = false;
        try
        {
            foreach (var item in associations.List())
            {
                string previous = item.Previous == null ? "—" : associations.Describe(item.Previous);
                FormatList.Children.Add(new CheckBox
                {
                    Tag = item.Extension, IsChecked = item.Enabled,
                    Content = new TextBlock
                    {
                        Text = Txt.Get("Message.FileAssociationDetails", item.Extension, associations.Describe(item.Current), previous),
                        TextWrapping = TextWrapping.Wrap
                    },
                    ToolTip = Txt.Get("Message.Progid0Backup1", item.Current, item.Previous ?? "—")
                });
            }
            ApplyFormats.IsEnabled = true;
            AssociationStatus.Text = Txt.Get("Message.ClickRefreshAfterMakingChangesIn");
        }
        catch (Exception ex) { AssociationStatus.Text = ex.Message; }
    }

    /// <summary>Zmienia zaznaczenia bez modyfikowania rejestru.</summary>
    private void SelectFormats(object sender, RoutedEventArgs e)
    {
        foreach (CheckBox box in FormatList.Children) box.IsChecked = sender is Button { Tag: "all" };
    }

    /// <summary>Stosuje wybór i wskazuje formaty wymagające zmiany w Windows.</summary>
    private void SaveFormats(object sender, RoutedEventArgs e)
    {
        var selected = FormatList.Children.OfType<CheckBox>().Where(box => box.IsChecked == true)
            .Select(box => (string)box.Tag).ToHashSet();
        try
        {
            var blocked = associations.Apply(selected, ProfileInstallation.Installed(InstallationService.Target)
                ? System.IO.Path.Combine(InstallationService.Target, BrokerFile.GetProjectName + ".exe") : Environment.ProcessPath ?? "");
            ImageAssociations.SHChangeNotify(0x08000000, 0, 0, 0);
            LoadFormats(sender, e);
            if (ApplyFormats.IsEnabled)
                AssociationStatus.Text = blocked.Length == 0
                    ? Txt.Get("Message.SavedOpenWindowsSettingsToChange")
                    : Txt.Get("Message.Kept0ChooseAnotherApplicationIn", string.Join(", ", blocked));
        }
        catch (Exception ex)
        {
            LoadFormats(sender, e);
            AssociationStatus.Text = Txt.Get("Message.CouldNotApplyAllChanges0", ex.Message);
        }
    }

    /// <summary>Otwiera systemowy wybór programu domyślnego.</summary>
    private void OpenDefaults(object sender, RoutedEventArgs e)
    {
        try
        {
            string uri = "ms-settings:defaultapps";
            if (associations.List().Any(entry => entry.Enabled))
                uri += "?registeredAppUser=" + Uri.EscapeDataString(ImageAssociations.Name);
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex) { AssociationStatus.Text = ex.Message; }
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
        if (vm.Preferences.OpenAssociations) ShowAssociations();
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
                var box = new CheckBox { Content = $"{ext}  ·  {reader}{features}", Width = 225, IsChecked = names.Contains(ext) };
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
