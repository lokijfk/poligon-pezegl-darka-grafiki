using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;
using System.Collections.ObjectModel;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Wirtualna gałąź lub skrót bez operacji przeznaczonych dla katalogów na dysku.</summary>
public sealed partial class SidebarItem : ObservableObject
{
    internal SidebarItem(string label, Action? open = null, string? hint = null)
    {
        Label = label;
        Hint = hint ?? label;
        if (open != null) Open = new RelayCommand(open);
    }

    [ObservableProperty] private string label = "";
    [ObservableProperty] private string hint = "";
    public IRelayCommand? Open { get; }
    /// <summary>Cel przypisania metadanych niezależny od języka etykiety.</summary>
    internal LibraryScope? DropScope { get; init; }
    [ObservableProperty] private bool dropTarget;
    public IRelayCommand? Clear { get; internal set; }
    public ObservableCollection<SidebarItem> Children { get; } = [];
    [ObservableProperty] private bool expanded;
}

public partial class MainWindowViewModel
{
    /// <summary>Kryteria i źródło bez referencji do zdjęć, miniaturek ani kontrolek galerii.</summary>
    private sealed record SearchEntry(string Folder, LibraryScope? Scope, SearchCriteria Query);
    private readonly List<SearchEntry> history = [];
    private readonly SidebarItem libraryRoot = new(Txt.Get("UI.Library")) { Expanded = true };
    private readonly SidebarItem albums = new(Txt.Get("Message.Albums"));
    private readonly SidebarItem tags = new(Txt.Get("UI.Tags"));
    private readonly SidebarItem ratings = new(Txt.Get("Message.Ratings"));
    private readonly SidebarItem searches = new(Txt.Get("Message.RecentSearches"));

    /// <summary>Puste gałęzie nie zajmują miejsca nad katalogami.</summary>
    public ObservableCollection<SidebarItem> Shortcuts { get; } = [];

    private void RefreshLanguage()
    {
        WindowTitle = Txt.Get("Message.PoligonImageViewer0", InstallationService.Version);
        foreach (var option in MenuSort) option.RefreshCaption();
        libraryRoot.Label = libraryRoot.Hint = Txt.Get("UI.Library");
        albums.Label = albums.Hint = Txt.Get("Message.Albums");
        tags.Label = tags.Hint = Txt.Get("UI.Tags");
        ratings.Label = ratings.Hint = Txt.Get("Message.Ratings");
        searches.Label = searches.Hint = Txt.Get("Message.RecentSearches");
        if (Library.CurrentScope is { } scope) Library.SelectScope(scope);
        for (int i = 0; i < history.Count; i++)
        {
            var entry = history[i];
            var origin = entry.Scope switch
            {
                { Kind: "favorites" } => Txt.Get("UI.Favorites"),
                { Kind: "rating" } rating => Txt.Get("Message.Rating0", rating.Rating),
                { Kind: "album" } album => Txt.Get("UI.AlbumLabel") + album.Value,
                { Kind: "tag" } tag => Txt.Get("UI.TagLabel") + tag.Value,
                _ => Path.GetFileName(Path.TrimEndingDirectorySeparator(entry.Folder))
            };
            string criteria = Describe(entry.Query);
            searches.Children[i].Label = $"{criteria} · {origin}";
            searches.Children[i].Hint = criteria + Environment.NewLine + (entry.Scope == null ? entry.Folder : origin);
        }
        RefreshLibraryLinks();
    }

    private void RefreshLibraryLinks()
    {
        var items = libraryRoot.Children;
        items.Clear();
        int count = Library.FavoriteCount;
        if (count > 0) items.Add(Link(Txt.Get("Message.Favorites0", count), new("favorites")));
        Fill(albums, Library.Albums.Select(a => Link(a, new("album", a))));
        Fill(tags, Library.Tags.Select(t => Link(t, new("tag", t))));
        Fill(ratings, Library.UsedRatings.Select(n => Link($"{n} ★", new("rating", Rating: n))));
        if (items.Count == 0) Shortcuts.Remove(libraryRoot);
        else if (!Shortcuts.Contains(libraryRoot)) Shortcuts.Insert(0, libraryRoot);

        SidebarItem Link(string label, LibraryScope scope) => new(label, () => OpenShortcut(scope))
        {
            DropScope = scope
        };
        void Fill(SidebarItem group, IEnumerable<SidebarItem> links)
        {
            group.Children.Clear();
            foreach (var link in links) group.Children.Add(link);
            if (group.Children.Count > 0) items.Add(group);
        }
    }

    /// <summary>Zapamiętuje tylko zatwierdzone zapytania. Ponowienie przenosi wpis na początek.</summary>
    private void ApplySearch()
    {
        string path = GalleryState.SelectedTreeItem;
        if (Search.Active is { } query && (Library.Active || path.Length > 0))
        {
            var entry = new SearchEntry(Library.Active ? "" : path, Library.CurrentScope, query);
            int index = history.IndexOf(entry);
            if (index >= 0)
            {
                history.RemoveAt(index);
                searches.Children.RemoveAt(index);
            }
            history.Insert(0, entry);
            string origin = Library.Active ? Library.Title : Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            string criteria = Describe(query);
            searches.Children.Insert(0, new($"{criteria} · {origin}", () => OpenShortcut(entry.Scope, entry),
                criteria + Environment.NewLine + (Library.Active ? Library.Title : path)));
            if (!Shortcuts.Contains(searches))
            {
                searches.Clear = ClearHistoryCommand;
                Shortcuts.Add(searches);
            }
        }
        StartGallery(path);
    }

    /// <summary>Rozróżnia również zapytania bez nazwy pliku.</summary>
    private static string Describe(SearchCriteria q)
    {
        var parts = new List<string>();
        if (q.Name.Length > 0) parts.Add(q.Name);
        if (q.Duplicates) parts.Add(Txt.Get("Message.Duplicates"));
        if (q.Similar is { } visual) parts.Add(Txt.Get("Message.SimilarityThreshold", Path.GetFileName(visual.Path), visual.Minimum));
        if (q.Recursive) parts.Add(Txt.Get("Message.Subfolders"));
        if (q.From != null || q.To != null) parts.Add($"{q.From:dd.MM.yyyy}–{q.To:dd.MM.yyyy}");
        if (q.MinBytes != null || q.MaxBytes != null) parts.Add($"{q.MinBytes / 1024}–{q.MaxBytes / 1024} KiB");
        if (q.MinWidth != null || q.MaxWidth != null) parts.Add(Txt.Get("Message.Width01Px", q.MinWidth, q.MaxWidth));
        if (q.MinHeight != null || q.MaxHeight != null) parts.Add(Txt.Get("Message.Height01Px", q.MinHeight, q.MaxHeight));
        return string.Join(", ", parts);
    }

    /// <summary>Wspólnie odtwarza źródło i filtry, zlecając jeden odczyt aktualnych plików.</summary>
    private void OpenShortcut(LibraryScope? scope, SearchEntry? entry = null)
    {
        string path = SelectedItem?.Path ?? SelectedTreePath;
        if (scope != null)
        {
            if (!Library.SelectScope(scope))
            {
                ShortcutError = Library.Message;
                return;
            }
        }
        else if (entry != null)
        {
            path = entry.Folder;
            var folder = FolderTree.Find(path);
            if (folder == null || !settings.Filter.AllowsFolder(path) || !Directory.Exists(path))
            {
                ShortcutError = Txt.Get("Message.SearchFolderUnavailable");
                return;
            }
            Library.Reset();
            SelectedItem = folder;
            FolderTree.SelectedPath = path;
            for (var parent = folder.Parent; parent != null; parent = parent.Parent) parent.IsExpanded = true;
            folder.IsSelected = true;
        }

        ShortcutError = "";
        if (!IsGallery)
        {
            ShowView("Gallery");
            SelectedViewWindow = "Gallery";
        }
        Search.Reset();
        if (entry != null) ShowSearchBar = true;
        StartGallery(path, entry?.Query);
    }

    [ObservableProperty] private string shortcutError = "";

    /// <summary>Usuwa historię z pamięci bez modyfikowania zapisanej biblioteki.</summary>
    [RelayCommand]
    private void ClearHistory()
    {
        history.Clear();
        searches.Children.Clear();
        Shortcuts.Remove(searches);
        ShortcutError = "";
    }
}
