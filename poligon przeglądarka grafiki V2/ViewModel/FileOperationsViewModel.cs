using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class FileOperationsViewModel : ObservableObject
{
    private readonly DirectoryTreeViewModel tree;
    private readonly GalleryViewModel gallery;
    private readonly BrokerIni settings;
    private readonly Action<TreeModel?> reload;
    private readonly ImageClipboard clipboard = new();

    internal FileOperationsViewModel(DirectoryTreeViewModel tree, GalleryViewModel gallery,
        BrokerIni settings, Action<TreeModel?> reload)
    {
        this.tree = tree;
        this.gallery = gallery;
        this.settings = settings;
        this.reload = reload;
    }

    internal TreeModel? MenuTarget { get; set; }

    private static void Report(Exception error, string title)
    {
        Log.Write(LogLevel.Error, $"{title}: {error.Message}");
        MessageBox.Show(error.Message, title);
    }

    internal string[] ImageExtensions => settings.ImageExtensions;

    private Photo[] Selection(object? parameter) => parameter is System.Collections.IList items
        ? items.OfType<Photo>().ToArray() : gallery.Photos.Where(photo => photo.IsSelected).ToArray();

    [RelayCommand]
    private void Copy(object? parameter) => SetClipboard(parameter, false);

    [RelayCommand]
    private void Cut(object? parameter) => SetClipboard(parameter, true);

    private void SetClipboard(object? parameter, bool cut)
    {
        string[] paths = Selection(parameter).Select(photo => photo.Path).ToArray();
        if (paths.Length == 0) return;
        try { Clipboard.SetDataObject(clipboard.Prepare(paths, cut), true); }
        catch (Exception ex) { Report(ex, "Nie zapisano danych w schowku"); }
        RefreshClipboard();
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PasteCommand), nameof(PasteToFolderCommand))]
    private bool canPaste;

    internal void RefreshClipboard()
    {
        try { CanPaste = clipboard.Read(Clipboard.GetDataObject(), settings.ImageExtensions).Paths.Length > 0; }
        catch (Exception ex)
        {
            CanPaste = false;
            Log.Write(LogLevel.Warning, ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanPaste))]
    private void Paste() => PasteInto(tree.SelectedItem);

    [RelayCommand(CanExecute = nameof(CanPaste))]
    private void PasteToFolder() => PasteInto(MenuTarget);

    [RelayCommand]
    private void PasteShortcut() => Paste();

    private void PasteInto(TreeModel? destination)
    {
        if (destination == null) return;
        try
        {
            var (paths, move) = clipboard.Read(Clipboard.GetDataObject(), settings.ImageExtensions);
            Transfer(paths, destination, !move, false);
            if (move && paths.All(path => !File.Exists(path)) &&
                clipboard.Read(Clipboard.GetDataObject(), settings.ImageExtensions).Move)
                Clipboard.Clear();
        }
        catch (Exception ex) { Report(ex, "Nie wklejono plików"); }
        RefreshClipboard();
    }

    internal void Transfer(string[] paths, TreeModel target, bool copy, bool includeFolders = true)
    {
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var extensions = settings.ImageExtensions;
        foreach (string path in paths)
        {
            try
            {
                if (includeFolders && Directory.Exists(path))
                {
                    string result = FileOperationService.TransferFolder(path, target.Path, copy);
                    var source = tree.Find(path);
                    var child = DirectoryService.ScanFolder(result, extensions);
                    target.AddChild(child);
                    target.IsExpanded = true;
                    if (!copy && source != null)
                    {
                        if (ContainsSelection(source)) SelectFolder(child);
                        Detach(source);
                    }
                }
                else if (FileOperationService.TransferImage(path, target.Path, copy, extensions) != null)
                {
                    changed.Add(target.Path);
                    if (!copy && Path.GetDirectoryName(path) is string parent) changed.Add(parent);
                }
            }
            catch (Exception ex) { Report(ex, "Nie ukończono operacji na pliku lub folderze"); }
        }

        foreach (string folder in changed)
        {
            var node = folder.Equals(target.Path, StringComparison.OrdinalIgnoreCase) ? target : tree.Find(folder);
            if (node != null) node.CountFiles = DirectoryService.CountFiles(folder, extensions);
        }
        if (tree.SelectedItem is TreeModel current && changed.Contains(current.Path)) reload(current);
    }

    internal void ReconcileDrag(IEnumerable<Photo> photos)
    {
        if (photos.Any(photo => gallery.Photos.Contains(photo) && !File.Exists(photo.Path)))
            reload(tree.SelectedItem);
    }

    internal void RenameFile(Photo? photo, string newName)
    {
        if (photo == null) return;
        try { PhotoHelper.Rename(photo, SafeFiles.Rename(photo.Path, newName, false)); }
        catch (Exception ex) { Report(ex, "Błąd zmiany nazwy pliku"); }
    }

    [RelayCommand]
    private void Recycle(object? parameter)
    {
        if (parameter is System.Collections.IList) DeleteFile(Selection(parameter));
    }

    [RelayCommand]
    private void DeletePermanently(object? parameter)
    {
        if (parameter is not System.Collections.IList) return;
        var photos = Selection(parameter);
        if (photos.Length > 0 && MessageBox.Show($"Trwale usunąć zaznaczone pliki ({photos.Length}) z pominięciem Kosza?",
            "Trwałe usuwanie", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            DeleteFile(photos, true);
    }

    internal void DeleteFile(Photo[] photos, bool permanently = false)
    {
        bool changed = false;
        foreach (var photo in photos)
        {
            if (FileOperationService.DeleteImage(photo.Path, permanently)) changed |= gallery.Photos.Remove(photo);
            else MessageBox.Show($"Nie udało się usunąć pliku {photo.Path}");
        }
        if (changed && tree.SelectedItem is TreeModel current)
        {
            current.CountFiles = DirectoryService.CountFiles(current.Path, settings.ImageExtensions);
            gallery.UpdateCount(current.CountFiles);
        }
    }

    internal TreeModel? AddFolder(TreeModel parent)
    {
        try
        {
            string path = FileOperationService.CreateFolder(parent.Path);
            var child = DirectoryService.ScanFolder(path, settings.ImageExtensions);
            parent.AddChild(child);
            parent.IsExpanded = true;
            return child;
        }
        catch (Exception ex) { Report(ex, "Nie utworzono folderu"); return null; }
    }

    private bool ContainsSelection(TreeModel folder)
    {
        for (var item = tree.SelectedItem; item != null; item = item.Parent)
            if (item == folder) return true;
        return false;
    }

    private void SelectFolder(TreeModel? node)
    {
        tree.SelectedItem = node;
        if (node != null) node.IsSelected = true;
        else tree.SelectedPath = string.Empty;
        reload(node);
    }

    internal void RenameFolder(TreeModel? node, string newName)
    {
        if (node == null) return;
        try
        {
            bool selected = ContainsSelection(node);
            string oldPath = node.Path;
            string target = SafeFiles.Rename(oldPath, newName, true);
            if (node.Parent == null) tree.RenameRoot(oldPath, target);
            node.Name = newName;
            node.Path = target;
            node.Children.Clear();
            node.Addchild(DirectoryService.ScanFolder(target, settings.ImageExtensions).Children);
            if (selected) SelectFolder(node);
        }
        catch (Exception ex) { Report(ex, "Błąd zmiany nazwy folderu"); }
    }

    private void Detach(TreeModel node)
    {
        if (node.Parent is TreeModel parent)
        {
            parent.Children.Remove(node);
            if (parent.Children.Count == 0) parent.IsExpanded = false;
        }
        else tree.RemoveRoot(node.Path);
    }

    [RelayCommand]
    private void DeleteFolder()
    {
        if (MenuTarget is not TreeModel node) return;
        MenuTarget = null;
        try
        {
            BrokerFile.DeleteDirectory(node.Path);
            if (ContainsSelection(node)) SelectFolder(node.Parent);
            Detach(node);
        }
        catch (Exception ex) { Report(ex, "Nie usunięto folderu"); }
    }
}
