using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.Control;
using poligon_pezeglądarka_grafiki.View.ext;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public partial class MainWindowViewModel
{
    private readonly FolderHistory folders;
    private bool CanGoBack() => folders.CanBack;
    private bool CanGoForward() => folders.CanForward;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void FolderBack() => NavigateFolder(false);

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void FolderForward() => NavigateFolder(true);

    private void UpdateNavigation()
    {
        FolderBackCommand.NotifyCanExecuteChanged();
        FolderForwardCommand.NotifyCanExecuteChanged();
    }

    private void NavigateFolder(bool forward)
    {
        TreeModel? target = null;
        var path = folders.Move(forward, p => (target = FolderTree.Find(p)) != null &&
            settings.Filter.AllowsFolder(p) && Directory.Exists(p));
        UpdateNavigation();
        if (path == null || target == null) return;
        for (var parent = target.Parent; parent != null; parent = parent.Parent)
            parent.IsExpanded = true;
        target.IsSelected = true;
        Search.Reset();
        OpenFolder(target);
    }

    /// <summary>Zapamiętuje zwykły katalog przed zmianą widoku lub wyczyszczeniem kolekcji.</summary>
    internal void RememberFolder()
    {
        if (SelectedViewModel is not Gallery view || GalleryState.IsFiltered || GalleryState.RestoringPosition ||
            string.IsNullOrEmpty(SelectedTreeItem) || Photos.Count == 0 ||
            view.Lista.GetGalleryPanel()?.GetPosition() is not { } pos || pos.Index >= Photos.Count) return;
        string? selected = (view.Lista.SelectedItem as Photo)?.Path ?? GalleryState.SelectedPhoto?.Path;
        folders.Remember(new(SelectedTreeItem, selected, Photos[pos.Index].Path, pos.Fraction, pos.Count));
    }

    internal void SaveFolderPositions()
    {
        RememberFolder();
        folders.Save();
    }

    /// <summary>Wyszukuje zdjęcia po ścieżkach również po zmianie sortowania lub usunięciu pliku.</summary>
    private GalleryPosition? RecallFolder(string folder)
    {
        if (SelectedViewModel is not Gallery gallery || folders.Get(folder) is not { } saved) return null;
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (saved.Selected != null) selected.Add(saved.Selected);
        return new(0, selected, saved.Anchor, Restore, saved.VisibleCount);

        void Restore()
        {
            if (SelectedViewModel != gallery || Photos.Count == 0) return;
            var list = gallery.Lista;
            var anchor = Photos.FirstOrDefault(p => StringComparer.OrdinalIgnoreCase.Equals(p.Path, saved.Anchor));
            var current = Photos.FirstOrDefault(p => selected.Contains(p.Path)) ?? anchor ?? Photos[0];
            list.SelectedItem = current;
            list.UpdateLayout();
            list.GetGalleryPanel()?.RestorePosition(Photos.IndexOf(anchor ?? current), anchor == null ? 0 : saved.WithinRow);
            list.UpdateLayout();
        }
    }
}
