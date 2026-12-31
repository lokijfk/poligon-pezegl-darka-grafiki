using System.Collections;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.View.Control;
using poligon_pezeglądarka_grafiki.View.ext;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public partial class MainWindowViewModel
{
    private FolderWatcher? watcher;

    /// <summary>Obserwuje tylko zwykły katalog. Okna modalne i przeciąganie mają pierwszeństwo.</summary>
    private void WatchFolder(GalleryRequest? request)
    {
        watcher?.Dispose();
        watcher = null;
        if (request == null || string.IsNullOrEmpty(request.Folder)) return;
        Selector? list = SelectedViewModel switch
        {
            Gallery g => g.Lista,
            GalleryCan c => c.Lista,
            FileList f => f.Lista,
            FileDataGrid d => d.Lista,
            _ => null
        };
        if (list == null) return;
        bool Ready() => Lock != Marker.Lock && Mouse.LeftButton == MouseButtonState.Released &&
            Application.Current?.MainWindow?.IsEnabled != false && list.IsLoaded;
        try
        {
            watcher = new FolderWatcher(request.Folder, request.Filter, (changes, modified) =>
            {
                if (!Ready()) return Task.FromResult(false);
                string Resolve(string path) => changes.GetValueOrDefault(path, path);
                return GalleryState.SynchronizeAsync(request, modified, Ready,
                    () => PinnedPaths(list, Resolve), () => CaptureList(list, Resolve),
                    count =>
                    {
                        if (FolderTree.Find(request.Folder) is { } folder) folder.CountFiles = count;
                    });
            });
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private static IList Selection(Selector list) => list is ListBox box ? box.SelectedItems : ((DataGrid)list).SelectedItems;

    /// <summary>Zachowuje zaznaczenia i widoczne wiersze po przesunięciu granicy strony.</summary>
    private HashSet<string> PinnedPaths(Selector list, Func<string, string> resolve)
    {
        var paths = Selection(list).OfType<Photo>().Select(p => resolve(p.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (list is ListBox box && box.GetGalleryPanel()?.GetPosition() is { } pos)
            foreach (var item in Photos.Skip(pos.Index).Take(pos.Count)) paths.Add(resolve(item.Path));
        return paths;
    }

    /// <summary>Przechwytuje bieżące zaznaczenie tuż przed podmianą wierszy, już po dekodowaniu.</summary>
    private Action CaptureList(Selector list, Func<string, string> resolve)
    {
        var active = (list.SelectedItem as Photo)?.Path;
        int index = list.SelectedIndex;
        var selection = Selection(list).OfType<Photo>().Select(p => resolve(p.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scroll = list.GetScrollViewer();
        double offset = scroll?.VerticalOffset ?? 0;
        var panel = (list as ListBox)?.GetGalleryPanel();
        var pos = panel?.GetPosition();
        string? anchor = pos is { } row && row.Index < Photos.Count ? resolve(Photos[row.Index].Path) : null;
        bool first = Photos.Count == 0;
        return () =>
        {
            if (Photos.Count == 0) return;
            var selected = Photos.Where(p => selection.Contains(p.Path)).ToArray();
            var primary = selected.FirstOrDefault(p => active != null &&
                StringComparer.OrdinalIgnoreCase.Equals(p.Path, resolve(active))) ?? selected.FirstOrDefault();
            if (primary == null && (index >= 0 || first)) primary = Photos[Math.Clamp(index, 0, Photos.Count - 1)];
            if (primary != null && list.SelectedItem != primary) list.SelectedItem = primary;
            var items = Selection(list);
            foreach (var photo in selected)
                if (!items.Contains(photo)) items.Add(photo);
            list.UpdateLayout();
            if (panel != null && pos is { } saved)
            {
                var top = Photos.FirstOrDefault(p => StringComparer.OrdinalIgnoreCase.Equals(p.Path, anchor));
                panel.RestorePosition(top == null ? Math.Min(saved.Index, Photos.Count - 1) : Photos.IndexOf(top), saved.Fraction);
            }
            else scroll?.ScrollToVerticalOffset(offset);
            list.UpdateLayout();
        };
    }
}
