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

    public string Label { get; }
    public string Hint { get; }
    public IRelayCommand? Open { get; }
    public IRelayCommand? Clear { get; internal set; }
    public ObservableCollection<SidebarItem> Children { get; } = [];
    [ObservableProperty] private bool expanded;
}

public partial class MainWindowViewModel
{
    /// <summary>Kryteria i źródło bez referencji do zdjęć, miniaturek ani kontrolek galerii.</summary>
    private sealed record SearchEntry(string Folder, LibraryScope? Scope, SearchCriteria Query);
    private readonly List<SearchEntry> history = [];
    private readonly SidebarItem libraryRoot = new("Biblioteka") { Expanded = true };
    private readonly SidebarItem albums = new("Albumy");
    private readonly SidebarItem tags = new("Tagi");
    private readonly SidebarItem ratings = new("Oceny");
    private readonly SidebarItem searches = new("Wyszukiwane");

    /// <summary>Puste gałęzie nie zajmują miejsca nad katalogami.</summary>
    public ObservableCollection<SidebarItem> Shortcuts { get; } = [];

    private void RefreshLibraryLinks()
    {
        var items = libraryRoot.Children;
        items.Clear();
        int count = Library.FavoriteCount;
        if (count > 0) items.Add(Link($"♥  Ulubione ({count})", new("favorites")));
        Fill(albums, Library.Albums.Select(a => Link(a, new("album", a))));
        Fill(tags, Library.Tags.Select(t => Link(t, new("tag", t))));
        Fill(ratings, Library.UsedRatings.Select(n => Link($"{n} ★", new("rating", Rating: n))));
        if (items.Count == 0) Shortcuts.Remove(libraryRoot);
        else if (!Shortcuts.Contains(libraryRoot)) Shortcuts.Insert(0, libraryRoot);

        SidebarItem Link(string label, LibraryScope scope) => new(label, () => OpenShortcut(scope));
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
        if (q.Duplicates) parts.Add("Duplikaty");
        if (q.Similar is { } visual) parts.Add($"Podobne do {Path.GetFileName(visual.Path)} (≥ {visual.Minimum}%)");
        if (q.Recursive) parts.Add("Podkatalogi");
        if (q.From != null || q.To != null) parts.Add($"{q.From:dd.MM.yyyy}–{q.To:dd.MM.yyyy}");
        if (q.MinBytes != null || q.MaxBytes != null) parts.Add($"{q.MinBytes / 1024}–{q.MaxBytes / 1024} KiB");
        if (q.MinWidth != null || q.MaxWidth != null) parts.Add($"Szer. {q.MinWidth}–{q.MaxWidth} px");
        if (q.MinHeight != null || q.MaxHeight != null) parts.Add($"Wys. {q.MinHeight}–{q.MaxHeight} px");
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
                ShortcutError = "Katalog wyszukiwania jest niedostępny.";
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
