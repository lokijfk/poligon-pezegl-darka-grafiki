using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.ext;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace poligon_pezeglądarka_grafiki.View.Control;

internal static class GalleryDragDrop
{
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

    internal static DragDropEffects ChooseEffect(DragDropEffects allowed, bool control)
    {
        bool copy = control || !allowed.HasFlag(DragDropEffects.Move);
        var effect = copy ? DragDropEffects.Copy : DragDropEffects.Move;
        return allowed.HasFlag(effect) ? effect : DragDropEffects.None;
    }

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
