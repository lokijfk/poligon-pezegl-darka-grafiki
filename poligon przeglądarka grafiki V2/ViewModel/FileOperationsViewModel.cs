using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Koordynuje operacje na dysku ze zmianami w galerii i drzewie katalogów.</summary>
public sealed partial class FileOperationsViewModel : ObservableObject
{
    /// <summary>Drzewo źródeł i miejsc docelowych.</summary>
    private readonly DirectoryTreeViewModel tree;
    /// <summary>Galeria wyświetlająca zawartość wybranego katalogu.</summary>
    private readonly GalleryViewModel gallery;
    /// <summary>Ustawienia obsługiwanych formatów obrazów.</summary>
    private readonly BrokerIni settings;
    /// <summary>Funkcja ponownego wczytania zawartości katalogu.</summary>
    private readonly Action<TreeModel?> reload;
    internal Action<TreeModel, HashSet<string>>? RefreshAfterTransfer { get; init; }
    /// <summary>Rozpoznaje pliki wycięte w tej instancji programu.</summary>
    private readonly ImageClipboard clipboard = new();

    /// <summary>Łączy operacje plikowe z bieżącym drzewem i galerią.</summary>
    internal FileOperationsViewModel(DirectoryTreeViewModel tree, GalleryViewModel gallery,
        BrokerIni settings, Action<TreeModel?> reload, IDialogService? dialogs = null)
    {
        this.dialogs = dialogs ?? new DialogService();
        this.tree = tree;
        this.gallery = gallery;
        this.settings = settings;
        this.reload = reload;
    }

    /// <summary>Katalog wskazany prawym przyciskiem myszy, niezależny od zaznaczenia.</summary>
    internal TreeModel? MenuTarget { get; set; }

    /// <summary>Zapisuje przyczynę błędu w dzienniku i wyświetla komunikat.</summary>
    private void Report(Exception error, string title)
    {
        Log.Write(LogLevel.Error, $"{title}: {error.Message}");
        dialogs.Show(new(title, error.Message, error: true));
    }

    /// <summary>Rozszerzenia dopuszczone przy przeciąganiu plików.</summary>
    internal string[] ImageExtensions => settings.ImageExtensions;

    /// <summary>Tworzy kopię zaznaczenia przed modyfikacją kolekcji.</summary>
    private Photo[] Selection(object? parameter) => parameter is System.Collections.IList items
        ? items.OfType<Photo>().ToArray() : gallery.Photos.Where(photo => photo.IsSelected).ToArray();

    /// <summary>Umieszcza ścieżki zdjęć w schowku do skopiowania.</summary>
    [RelayCommand]
    private void Copy(object? parameter) => SetClipboard(parameter, false);

    /// <summary>Oznacza zdjęcia do przeniesienia przy wklejaniu.</summary>
    [RelayCommand]
    private void Cut(object? parameter) => SetClipboard(parameter, true);

    /// <summary>Zapisuje niepuste zaznaczenie w schowku i odświeża dostępność poleceń.</summary>
    private void SetClipboard(object? parameter, bool cut)
    {
        string[] paths = Selection(parameter).Select(photo => photo.Path).ToArray();
        if (paths.Length == 0) return;
        try { Clipboard.SetDataObject(clipboard.Prepare(paths, cut), true); }
        catch (Exception ex) { Report(ex, Txt.Get("Message.CouldNotWriteToClipboard")); }
        RefreshClipboard();
    }

    /// <summary>Określa dostępność wklejania w menu.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PasteCommand), nameof(PasteToFolderCommand))]
    private bool canPaste;

    /// <summary>Sprawdza, czy schowek zawiera obsługiwane obrazy.</summary>
    internal void RefreshClipboard()
    {
        try { CanPaste = clipboard.Read(Clipboard.GetDataObject(), settings.ImageExtensions).Paths.Length > 0; }
        catch (Exception ex)
        {
            CanPaste = false;
            Log.Write(LogLevel.Warning, ex.Message);
        }
    }

    /// <summary>Wkleja do aktualnie wybranego katalogu.</summary>
    [RelayCommand(CanExecute = nameof(CanPaste))]
    private void Paste() => PasteInto(tree.SelectedItem);

    /// <summary>Wkleja do katalogu wskazanego w menu kontekstowym.</summary>
    [RelayCommand(CanExecute = nameof(CanPaste))]
    private void PasteToFolder() => PasteInto(MenuTarget);

    /// <summary>Obsługuje skrót wklejania niezależnie od stanu menu.</summary>
    [RelayCommand]
    private void PasteShortcut() => Paste();

    /// <summary>Wkleja pliki i czyści schowek tylko po zakończonym przeniesieniu tych samych danych.</summary>
    private void PasteInto(TreeModel? destination)
    {
        if (destination == null) return;
        try
        {
            var (paths, move) = clipboard.Read(Clipboard.GetDataObject(), settings.ImageExtensions);
            Transfer(paths, destination, !move);
            if (move && paths.All(path => !File.Exists(path)) &&
                clipboard.Read(Clipboard.GetDataObject(), settings.ImageExtensions).Move)
                Clipboard.Clear();
        }
        catch (Exception ex) { Report(ex, Txt.Get("Message.CouldNotPasteFiles")); }
        RefreshClipboard();
    }

    /// <summary>Kopiuje lub przenosi elementy, po czym aktualizuje liczniki zmienionych katalogów.</summary>
    /// <param name="paths">Ścieżki zaznaczonych elementów.</param>
    /// <param name="target">Węzeł docelowy w drzewie.</param>
    /// <param name="copy">Wartość <see langword="true"/> oznacza kopiowanie, a <see langword="false"/> przenoszenie.</param>
    /// <param name="includeFolders">Określa, czy oprócz obrazów przyjmować całe katalogi.</param>
    internal void Transfer(string[] paths, TreeModel target, bool copy, bool includeFolders = true)
    {
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var moved = new List<(string, string?)>();
        var session = new TransferSession(paths, target.Path, copy, includeFolders, settings.ImageExtensions,
            settings.ShowTransferProgress, settings.TransferThreshold);
        if (session.Interactive)
        {
            var window = new View.TransferWindow(new TransferViewModel(session))
            {
                Owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current.MainWindow
            };
            window.ShowDialog();
        }
        else
        {
            if (paths.Length == 1 && !Directory.Exists(paths[0]))
                session.Run(false, CancellationToken.None, (_, _) => { });
            else RunWithoutWindow(session);
            foreach (string error in session.Errors)
                Report(new IOException(error), Txt.Get("Message.FileOrFolderOperationIncomplete"));
        }
        var filter = settings.Filter;
        foreach (var change in session.Changes)
        {
            string path = change.Source;
            try
            {
                if (change.Folder)
                {
                    string result = change.Destination;
                    if (!copy) gallery.Library?.Relocate([(path, result)], folder: true);
                    var source = tree.Find(path);
                    var child = DirectoryService.ScanFolder(result, filter);
                    if (filter.Show(child)) target.AddChild(child);
                    target.IsExpanded = true;
                    if (!copy && source != null)
                    {
                        if (ContainsSelection(source)) SelectFolder(filter.Show(child) ? child : target);
                        Detach(source);
                    }
                }
                else
                {
                    if (!copy) moved.Add((path, change.Destination));
                    changed.Add(target.Path);
                    if (!copy && Path.GetDirectoryName(path) is string parent) changed.Add(parent);
                }
            }
            catch (Exception ex) { Report(ex, Txt.Get("Message.FileOrFolderOperationIncomplete")); }
        }

        if (moved.Count != 0) gallery.Library?.Relocate(moved);
        foreach (string folder in changed)
        {
            var node = folder.Equals(target.Path, StringComparison.OrdinalIgnoreCase) ? target : tree.Find(folder);
            if (node == null) continue;
            node.CountFiles = DirectoryService.CountFiles(folder, filter);
            Prune(node, filter);
        }
        if (tree.SelectedItem is TreeModel current && (changed.Contains(current.Path) || gallery.IsFiltered && changed.Count > 0))
        {
            RefreshTransferFolder(current, moved.Select(m => m.Item1));
        }
    }

    /// <summary>Obsługa upuszczenia musi zaczekać na zapis. W tym czasie WPF nadal odrysowuje okno.</summary>
    private static void RunWithoutWindow(TransferSession session)
    {
        var owner = Application.Current.MainWindow;
        var frame = new System.Windows.Threading.DispatcherFrame();
        bool enabled = owner?.IsEnabled == true;
        var cursor = System.Windows.Input.Mouse.OverrideCursor;
        try
        {
            if (enabled) owner!.IsEnabled = false;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            var work = Task.Run(() => session.Run(false, CancellationToken.None, (_, _) => { }));
            work.GetAwaiter().OnCompleted(() => frame.Continue = false);
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            work.GetAwaiter().GetResult();
        }
        finally
        {
            System.Windows.Input.Mouse.OverrideCursor = cursor;
            if (enabled) owner!.IsEnabled = true;
        }
    }

    private void RefreshTransferFolder(TreeModel? current, IEnumerable<string> removed)
    {
        if (current != null && RefreshAfterTransfer != null)
            RefreshAfterTransfer(current, removed.ToHashSet(StringComparer.OrdinalIgnoreCase));
        else reload(current);
    }

    /// <summary>Odświeża galerię, jeśli przeciągnięty plik zniknął z dysku pod poprzednią ścieżką.</summary>
    internal void ReconcileDrag(IEnumerable<Photo> photos)
    {
        var missing = photos.Where(photo => gallery.Photos.Contains(photo) && !File.Exists(photo.Path)).ToArray();
        if (missing.Length == 0) return;
        if (tree.SelectedItem is TreeModel current)
            current.CountFiles = DirectoryService.CountFiles(current.Path, settings.Filter);
        RefreshTransferFolder(tree.SelectedItem, missing.Select(p => p.Path));
    }

    /// <summary>Kopiuje wyłącznie tekst ścieżki, bez listy plików i znaczników wycięcia.</summary>
    [RelayCommand(CanExecute = nameof(HasPath))]
    private void CopyPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try { Clipboard.SetText(path); }
        catch (System.Runtime.InteropServices.ExternalException ex) { Report(ex, Txt.Get("Message.CouldNotCopyPath")); }
    }

    private static bool HasPath(string? path) => !string.IsNullOrEmpty(path);

    /// <summary>Zmienia nazwę pliku i aktualizuje powiązany obiekt zdjęcia.</summary>
    internal void RenameFile(Photo? photo, string newName)
    {
        if (photo == null) return;
        try
        {
            string oldPath = photo.Path;
            PhotoHelper.Rename(photo, SafeFiles.Rename(oldPath, newName, false));
            gallery.Library?.Relocate([(oldPath, photo.Path)]);
            if (gallery.IsFiltered) { RefreshResults([photo]); return; }
            var filter = settings.Filter;
            if (!filter.AllowsFile(photo.Path) && tree.SelectedItem is TreeModel current)
            {
                current.CountFiles = DirectoryService.CountFiles(current.Path, filter);
                Prune(current, filter);
                reload(tree.SelectedItem);
            }
        }
        catch (Exception ex) { Report(ex, Txt.Get("Message.FileRenameError")); }
    }

    /// <summary>Przenosi zaznaczone zdjęcia do Kosza.</summary>
    [RelayCommand]
    private void Recycle(object? parameter)
    {
        if (parameter is System.Collections.IList) DeleteFile(Selection(parameter));
    }

    /// <summary>Wymaga potwierdzenia przed usunięciem zdjęć z pominięciem Kosza.</summary>
    [RelayCommand]
    private void DeletePermanently(object? parameter)
    {
        if (parameter is not System.Collections.IList) return;
        var photos = Selection(parameter);
        if (photos.Length > 0 && dialogs.Show(new(Txt.Get("Message.PermanentlyDeletePhotos"),
            Txt.Get("Message.SelectedFiles0FilesWillBypass", photos.Length),
            Txt.Get("Message.DeletePermanently"), destructive: true)) == DialogChoice.Accept)
            DeleteFile(photos, true);
    }

    /// <summary>Usuwa zdjęcia i aktualizuje licznik na podstawie zawartości dysku.</summary>
    internal void DeleteFile(Photo[] photos, bool permanently = false)
    {
        bool changed = false;
        var removed = new List<(string, string?)>();
        foreach (var photo in photos)
        {
            if (FileOperationService.DeleteImage(photo.Path, permanently))
            {
                removed.Add((photo.Path, null));
                changed |= gallery.Photos.Remove(photo);
            }
            else dialogs.Show(new(Txt.Get("Message.CouldNotDeleteFile"), photo.Path, error: true));
        }
        if (removed.Count != 0) gallery.Library?.Relocate(removed);
        if (changed && gallery.IsFiltered) { RefreshResults(photos); return; }
        if (changed && tree.SelectedItem is TreeModel current)
        {
            current.CountFiles = DirectoryService.CountFiles(current.Path, settings.Filter);
            gallery.UpdateCount(current.CountFiles);
            Prune(current, settings.Filter);
        }
    }

    /// <summary>Wyniki mogą pochodzić z różnych gałęzi drzewa. Przelicza źródła i ponawia zapytanie.</summary>
    private void RefreshResults(Photo[] photos)
    {
        var filter = settings.Filter;
        foreach (var path in photos.Select(p => Path.GetDirectoryName(p.Path)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (path == null || tree.Find(path) is not TreeModel node) continue;
            node.CountFiles = DirectoryService.CountFiles(path, filter);
            Prune(node, filter);
        }
        reload(tree.SelectedItem);
    }

    /// <summary>Tworzy podkatalog i dodaje odpowiadający mu węzeł.</summary>
    internal TreeModel? AddFolder(TreeModel parent)
    {
        try
        {
            string path = FileOperationService.CreateFolder(parent.Path);
            var child = DirectoryService.ScanFolder(path, settings.Filter);
            parent.AddChild(child);
            parent.IsExpanded = true;
            return child;
        }
        catch (Exception ex) { Report(ex, Txt.Get("Message.CouldNotCreateFolder")); return null; }
    }

    /// <summary>Sprawdza, czy zaznaczenie wskazuje dany katalog lub jego potomka.</summary>
    private bool ContainsSelection(TreeModel folder)
    {
        for (var item = tree.SelectedItem; item != null; item = item.Parent)
            if (item == folder) return true;
        return false;
    }

    /// <summary>Ustawia zaznaczenie i wczytuje odpowiadającą mu galerię.</summary>
    private void SelectFolder(TreeModel? node)
    {
        tree.SelectedItem = node;
        if (node != null) node.IsSelected = true;
        else tree.SelectedPath = string.Empty;
        reload(node);
    }

    /// <summary>Zmienia nazwę katalogu i odtwarza gałąź z aktualnymi ścieżkami.</summary>
    internal void RenameFolder(TreeModel? node, string newName)
    {
        if (node == null) return;
        try
        {
            bool selected = ContainsSelection(node);
            string oldPath = node.Path;
            string target = SafeFiles.Rename(oldPath, newName, true);
            gallery.Library?.Relocate([(oldPath, target)], folder: true);
            if (node.Parent == null) tree.RenameRoot(oldPath, target);
            node.Name = newName;
            node.Path = target;
            var filter = settings.Filter;
            var updated = DirectoryService.ScanFolder(target, filter);
            node.CountFiles = updated.CountFiles;
            node.Children.Clear();
            node.Addchild(updated.Children);
            if (!filter.Show(node)) Prune(node, filter);
            else if (selected) SelectFolder(node);
        }
        catch (Exception ex) { Report(ex, Txt.Get("Message.FolderRenameError")); }
    }

    /// <summary>Ukrywa pustą gałąź bez usuwania zapisanego katalogu głównego.</summary>
    private void Prune(TreeModel node, BrowsingFilter filter)
    {
        if (filter.Show(node)) return;
        bool selected = ContainsSelection(node);
        TreeModel? visible = node;
        while (visible != null && !filter.Show(visible))
        {
            var parent = visible.Parent;
            if (parent == null) tree.Tree.Remove(visible);
            else parent.Children.Remove(visible);
            visible = parent;
        }
        if (selected) SelectFolder(visible);
    }

    /// <summary>Odłącza węzeł od rodzica lub usuwa go z listy korzeni.</summary>
    private void Detach(TreeModel node)
    {
        if (node.Parent is TreeModel parent)
        {
            parent.Children.Remove(node);
            if (parent.Children.Count == 0) parent.IsExpanded = false;
            Prune(parent, settings.Filter);
        }
        else tree.RemoveRoot(node.Path);
    }

    /// <summary>Przenosi katalog z menu kontekstowego do Kosza i aktualizuje drzewo.</summary>
    [RelayCommand]
    private void DeleteFolder()
    {
        if (MenuTarget is not TreeModel node) return;
        MenuTarget = null;
        try
        {
            BrokerFile.DeleteDirectory(node.Path);
            if (!Directory.Exists(node.Path)) gallery.Library?.Relocate([(node.Path, null)], folder: true);
            if (ContainsSelection(node)) SelectFolder(node.Parent);
            Detach(node);
        }
        catch (Exception ex) { Report(ex, Txt.Get("Message.CouldNotDeleteFolder")); }
    }
    private readonly IDialogService dialogs;
}
