using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.ext;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Wspólna obsługa przeciągania między galerią, drzewem i innymi aplikacjami.</summary>
internal static class GalleryDragDrop
{
    /// <summary>Przekazuje zaznaczenie do systemu i po przeniesieniu sprawdza stan plików.</summary>
    internal static void Start(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed ||
            sender is not ListBox { DataContext: MainWindowViewModel vm } list ||
            list.GetListBoxItem(e.GetPosition(list))?.DataContext is not Photo current) return;

        Photo[] photos = list.SelectedItems.Count == 0 ? [current] : list.SelectedItems.OfType<Photo>().ToArray();
        var data = new DataObject(DataFormats.FileDrop, photos.Select(photo => photo.Path).ToArray());
        var effect = DragDrop.DoDragDrop(list, data, DragDropEffects.Copy | DragDropEffects.Move);
        if (effect == DragDropEffects.Move) vm.Files.ReconcileDrag(photos);
    }

    /// <summary>Uwzględnia klawisz Ctrl i operacje dozwolone przez źródło danych.</summary>
    /// <param name="allowed">Operacje dozwolone przez źródło przeciągania.</param>
    /// <param name="control">Informacja o wciśnięciu klawisza Ctrl.</param>
    /// <returns>Kopiowanie, przeniesienie lub brak dozwolonej operacji.</returns>
    internal static DragDropEffects ChooseEffect(DragDropEffects allowed, bool control)
    {
        bool copy = control || !allowed.HasFlag(DragDropEffects.Move);
        var effect = copy ? DragDropEffects.Copy : DragDropEffects.Move;
        return allowed.HasFlag(effect) ? effect : DragDropEffects.None;
    }

    /// <summary>Sprawdza cel i formaty danych, a przy upuszczeniu uruchamia transfer.</summary>
    internal static void Handle(object sender, DragEventArgs e, bool drop = false)
    {
        e.Effects = DragDropEffects.None;
        e.Handled = true;
        if (sender is not FrameworkElement { DataContext: MainWindowViewModel vm } ||
            e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;

        TreeModel? target = vm.SelectedItem;
        bool includeFolders = sender is TreeView;
        if (sender is TreeView tree)
            target = tree.GetItem(e.GetPosition(tree))?.DataContext as TreeModel;
        if (target == null) return;

        var extensions = vm.Files.ImageExtensions;
        if (!paths.All(path => (includeFolders && Directory.Exists(path)) ||
            (File.Exists(path) && extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)))) return;

        e.Effects = ChooseEffect(e.AllowedEffects, e.KeyStates.HasFlag(DragDropKeyStates.ControlKey));
        if (drop && e.Effects != DragDropEffects.None)
            vm.Files.Transfer(paths, target, e.Effects == DragDropEffects.Copy, includeFolders);
    }
}
