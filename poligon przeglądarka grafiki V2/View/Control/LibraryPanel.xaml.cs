using System.Windows.Controls;
using System.Windows.Threading;
using poligon_pezeglądarka_grafiki.ViewModel;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Panel organizacji zdjęć w galerii.</summary>
public partial class LibraryPanel : UserControl
{
    /// <summary>Inicjuje kontrolki biblioteki.</summary>
    public LibraryPanel() => InitializeComponent();

    /// <summary>Odtwarza menu z aktualnymi tagami, albumami i językiem po każdym otwarciu.</summary>
    internal void AttachMenu(ListBox list)
    {
        var menu = list.ContextMenu!;
        var add = new MenuItem();
        var remove = new MenuItem();
        menu.Items.Insert(1, add);
        menu.Items.Insert(2, remove);
        remove.Click += (_, _) =>
        {
            if (list.DataContext is not MainWindowViewModel vm) return;
            vm.Library.Expanded = true;
            vm.Library.Removing = true;
            vm.Library.RefreshRemovals();
            Dispatcher.InvokeAsync(() => RemovalSection.BringIntoView(), DispatcherPriority.Input);
        };
        list.SelectionChanged += (_, e) =>
        {
            if (e.OriginalSource == list && list.DataContext is MainWindowViewModel vm && IsVisible)
                vm.Library.RefreshRemovals();
        };
        menu.Opened += (_, _) =>
        {
            if (list.DataContext is not MainWindowViewModel vm) return;
            var library = vm.Library;
            add.Header = Txt.Get("UI.AddToMenu");
            add.IsEnabled = list.SelectedItems.Count > 0;
            remove.Header = Txt.Get("UI.RemoveFromMenu");
            remove.Visibility = library.HasAssignments() ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            add.Items.Clear();
            var ratings = new MenuItem { Header = Txt.Get("Message.Ratings") };
            foreach (int stars in Enumerable.Range(1, 5))
                ratings.Items.Add(new MenuItem { Header = new string('★', stars), Command = library.MarkCommand,
                    CommandParameter = stars.ToString(), ToolTip = Txt.Get("Message.Rating0", stars) });
            ratings.Items.Add(new Separator());
            ratings.Items.Add(new MenuItem { Header = Txt.Get("UI.ClearRating"), Command = library.MarkCommand, CommandParameter = "0" });
            add.Items.Add(ratings);
            add.Items.Add(NamesMenu(library, false));
            add.Items.Add(new MenuItem { Header = Txt.Get("UI.Favorites"), Command = library.AddFavoritesCommand });
            add.Items.Add(NamesMenu(library, true));
        };
    }

    /// <summary>Pierwsza pozycja otwiera edytor również wtedy, gdy lista jest jeszcze pusta.</summary>
    private MenuItem NamesMenu(LibraryViewModel library, bool album)
    {
        var group = new MenuItem { Header = Txt.Get(album ? "Message.Albums" : "UI.Tags") };
        var create = new MenuItem { Header = Txt.Get(album ? "UI.NewAlbumMenu" : "UI.NewTagMenu") };
        create.Click += (_, _) =>
        {
            library.Expanded = true;
            library.Removing = false;
            if (album) library.Album = "";
            else library.Tag = "";
            var input = album ? AlbumInput : TagInput;
            // Menu oddaje fokus dopiero po zamknięciu podmenu.
            Dispatcher.InvokeAsync(() =>
            {
                input.BringIntoView();
                input.Focus();
            }, DispatcherPriority.Input);
        };
        group.Items.Add(create);
        var names = album ? library.Albums : library.Tags;
        if (names.Length > 0) group.Items.Add(new Separator());
        foreach (string name in names)
            group.Items.Add(new MenuItem { Header = new TextBlock { Text = name },
                Command = album ? library.AssignAlbumCommand : library.AssignTagCommand, CommandParameter = name });
        return group;
    }
}
