using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.View.ext;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;

namespace poligon_pezeglądarka_grafiki.View.Control;

public partial class Gallery
{
    /// <summary>Kolumny wspólne dla nagłówka i widocznych wierszy listy.</summary>
    public GridViewColumnCollection FileColumns { get; } = new();
    private readonly Dictionary<string, GridViewColumn> available = new();
    private readonly DispatcherTimer persist = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private long selectedBytes;

    private void UpdateSummary(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != Lista || DataContext is not MainWindowViewModel vm || vm.SelectedViewModel != this) return;
        // Poza ekranem nie ma kontenera ListBoxItem, który przekazałby zmianę do zdjęcia.
        foreach (Photo p in e.RemovedItems)
        {
            p.IsSelected = false;
            selectedBytes -= p.Size;
        }
        foreach (Photo p in e.AddedItems)
        {
            p.IsSelected = true;
            selectedBytes += p.Size;
        }
        if (Lista.SelectedItems.Count == 0) selectedBytes = 0;
        vm.GalleryState.SelectionSummary = Lista.SelectedItems.Count == 0 ? "" :
            $"{Lista.SelectedItems.Count} · {Converters.SizeConverter.Format(selectedBytes)}";
    }

    private void SetupColumns()
    {
        var settings = BrokerIni.GetBroker();
        string[] saved = settings.ListColumns.Split(';');
        var menu = new ContextMenu();
        ChooseColumns.ContextMenu = menu;
        ColumnHeaders.ContextMenu = menu;
        ColumnHeaders.Columns = FileColumns;
        ScrollViewer.SetHorizontalScrollBarVisibility(Lista, ScrollBarVisibility.Auto);
        Lista.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            if (e.HorizontalChange != 0) HeaderScroll.ScrollToHorizontalOffset(e.HorizontalOffset);
        }));
        persist.Tick += (_, _) => SaveColumns();
        Unloaded += (_, _) => { if (persist.IsEnabled) SaveColumns(); };
        Add("Nazwa", "Name", 330, null);
        Add("Format", "ExtensionColumn", 92, new Binding(nameof(Photo.Extension)));
        Add("Wielkość", "FileSizeColumn", 116, new Binding(nameof(Photo.Size)) { Converter = new Converters.SizeConverter() });
        Add("Data", "ModifiedDate", 186, new Binding(nameof(Photo.DateModified)) { StringFormat = "yyyy-MM-dd HH:mm" });
        Add("Dimensions", "ListDimensions", 146, new Binding(nameof(Photo.Dimensions)), false);
        Add("Rating", "ListRating", 115, new Binding(nameof(Photo.Stars)), false);
        Add("Taken", "ListTaken", 190, new Binding(nameof(Photo.Taken)), false);
        UpdateWidth();
        UpdateArrows();
        Loaded += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                foreach (var item in vm.MenuSort) PropertyChangedEventManager.AddHandler(item, SortChanged, nameof(item.IsChecked));
        };
        Unloaded += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                foreach (var item in vm.MenuSort) PropertyChangedEventManager.RemoveHandler(item, SortChanged, nameof(item.IsChecked));
        };

        void Add(string key, string resource, int width, Binding? binding, bool visible = true)
        {
            string caption = Txt.Get("UI." + resource);
            var entry = saved.FirstOrDefault(x => x.StartsWith(key + "=", StringComparison.Ordinal));
            if (entry != null && int.TryParse(entry[(key.Length + 1)..], out int n) && Math.Abs((long)n) is >= 48 and <= 2000)
            {
                width = Math.Abs(n);
                visible = n > 0 || binding == null;
            }
            var header = new GridViewColumnHeader { Content = caption, Tag = caption, ToolTip = caption };
            header.Style = (Style)Resources["FileColumnHeader"];
            header.Click += (_, _) =>
            {
                if (DataContext is MainWindowViewModel vm) vm.SortByColumn(key);
            };
            var column = new GridViewColumn { Header = header, Width = width };
            if (binding == null) column.CellTemplate = (DataTemplate)Resources["NameCell"];
            else column.DisplayMemberBinding = binding;
            available.Add(key, column);
            if (visible) FileColumns.Add(column);
            ((INotifyPropertyChanged)column).PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(column.Width)) return;
                if (!double.IsFinite(column.Width)) column.Width = Math.Max(70, column.ActualWidth);
                column.Width = Math.Clamp(column.Width, binding == null ? 125 : 48, 2000);
                UpdateWidth();
                persist.Stop();
                persist.Start();
            };
            if (binding == null) return;
            var option = new MenuItem { Header = caption, IsCheckable = true, IsChecked = visible, StaysOpenOnClick = true };
            option.Click += (_, _) =>
            {
                if (option.IsChecked)
                    FileColumns.Insert(available.Values.TakeWhile(c => c != column).Count(FileColumns.Contains), column);
                else FileColumns.Remove(column);
                UpdateWidth();
                SaveColumns();
            };
            menu.Items.Add(option);
        }
    }

    private void SortChanged(object? sender, PropertyChangedEventArgs e) => Dispatcher.InvokeAsync(UpdateArrows);

    private void UpdateArrows()
    {
        var settings = BrokerIni.GetBroker();
        foreach (var (key, column) in available)
        {
            var header = (GridViewColumnHeader)column.Header;
            header.Content = header.Tag + (key != settings.Sortowaniekryterium ? "" :
                settings.Sortowaniekierunek == "Malejąco" ? " ▼" : " ▲");
        }
    }

    private void UpdateWidth()
    {
        Lista.Tag = FileColumns.Sum(c => c.Width) + 10;
        Lista.GetGalleryPanel()?.InvalidateMeasure();
    }

    /// <summary>Ujemna szerokość zapamiętuje ukrytą kolumnę wraz z jej rozmiarem.</summary>
    private void SaveColumns()
    {
        persist.Stop();
        BrokerIni.GetBroker().ListColumns = string.Join(";", available.Select(pair =>
            $"{pair.Key}={(FileColumns.Contains(pair.Value) ? 1 : -1) * (int)Math.Round(pair.Value.Width)}"));
    }

    private void ChooseColumns_Click(object sender, RoutedEventArgs e)
    {
        ChooseColumns.ContextMenu.PlacementTarget = ChooseColumns;
        ChooseColumns.ContextMenu.Placement = PlacementMode.Bottom;
        ChooseColumns.ContextMenu.IsOpen = true;
    }
}
