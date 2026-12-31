using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Zakres biblioteki niezależny od późniejszych zmian pól formularza.</summary>
internal sealed record LibraryScope(string Kind, string Value = "", int Rating = 0);

/// <summary>Organizacja zaznaczonych zdjęć i widoki łączące pliki z wielu katalogów.</summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly PhotoLibrary store;
    private readonly GalleryViewModel gallery;
    private readonly Func<Photo[]> selection;
    private readonly Action reload;
    private readonly IDialogService dialogs;
    private Func<PhotoLabels, bool>? matches;
    internal LibraryScope? CurrentScope { get; private set; }
    internal int FavoriteCount => store.FavoriteCount;
    internal IEnumerable<int> UsedRatings => store.UsedRatings;
    internal event Action? ChoicesChanged;
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    internal LibraryViewModel(PhotoLibrary store, GalleryViewModel gallery, Func<Photo[]> selection,
        Action reload, IDialogService dialogs)
    {
        this.store = store;
        this.gallery = gallery;
        this.selection = selection;
        this.reload = reload;
        this.dialogs = dialogs;
        Message = store.Error ?? "";
        gallery.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(GalleryViewModel.SelectedPhoto)) RefreshSelection();
        };
    }

    /// <summary>Widoczność narzędzi organizacji w galerii.</summary>
    [ObservableProperty] private bool expanded;
    [ObservableProperty] private string tag = "";
    [ObservableProperty] private string album = "";
    [ObservableProperty] private string newAlbum = "";
    [ObservableProperty] private string message = "";
    [ObservableProperty] private string title = "";
    [ObservableProperty] private int ratingIndex;
    /// <summary>Lista nazw dostępnych w edytowalnym polu tagów.</summary>
    public string[] Tags => store.Tags.ToArray();
    /// <summary>Lista albumów obejmuje także puste albumy.</summary>
    public string[] Albums => store.Albums.ToArray();
    /// <summary>Wybrano widok biblioteki zamiast katalogu.</summary>
    public bool Active => matches != null;
    internal string[]? Paths => matches == null ? null : store.Select(matches);
    internal int RatingFor(string path) => store.Get(path).Rating;

    private void RefreshBadge(Photo photo)
    {
        photo.LibraryBadge = Badge(photo.Path);
        photo.Rating = RatingFor(photo.Path);
    }
    internal string Badge(string path) => store.Get(path).Badge;
    private PhotoLabels Current => gallery.SelectedPhoto is Photo p ? store.Get(p.Path) : PhotoLabels.Empty;
    /// <summary>Stan ulubionych aktywnego zdjęcia.</summary>
    public string Heart => Current.Favorite ? "♥" : "♡";
    /// <summary>Ocena aktywnego zdjęcia.</summary>
    public string[] Stars => Enumerable.Range(1, 5).Select(n => n <= Current.Rating ? "★" : "☆").ToArray();
    /// <summary>Podpis i wszystkie przypisania aktywnego zdjęcia.</summary>
    public string Summary => gallery.SelectedPhoto is Photo p
        ? Txt.Get("Message.PhotoTagsAndAlbums", p.Name, Display(Current.Tags), Display(Current.Albums))
        : Txt.Get("Message.SelectPhotosToLabel");

    private static string Display(string[] values) => values.Length == 0 ? "—" : string.Join(", ", values);

    private void RefreshSelection()
    {
        RefreshRemovals();
        OnPropertyChanged(nameof(Heart));
        OnPropertyChanged(nameof(Stars));
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>Oceny mają osobne polecenie czyszczenia i nie są przypisaniami.</summary>
    internal bool HasAssignments() => selection().Any(photo =>
    {
        var labels = store.Get(photo.Path);
        return labels.Favorite || labels.Tags.Length > 0 || labels.Albums.Length > 0;
    });

    public sealed record Removal(string Label, IRelayCommand Detach);
    [ObservableProperty] private Removal[] removals = [];
    [ObservableProperty] private bool removing;

    partial void OnRemovingChanged(bool value)
    {
        if (value) RefreshRemovals();
    }

    /// <summary>Zamyka panel i odznacza przycisk biblioteki na pasku.</summary>
    [RelayCommand]
    private void ClosePanel() => Expanded = false;

    partial void OnExpandedChanged(bool value)
    {
        if (!value) Removing = false;
    }

    /// <summary>Grupuje przypisania zaznaczonych zdjęć. Nazwy albumu i tagu mogą być identyczne.</summary>
    internal void RefreshRemovals()
    {
        if (!Removing) return;
        var labels = selection().Select(p => store.Get(p.Path)).ToArray();
        var items = new List<Removal>();
        int favorites = labels.Count(p => p.Favorite);
        if (favorites > 0)
            items.Add(new(Txt.Get("Message.Favorites0", favorites), new RelayCommand(() => Detach(new("favorites")))));
        foreach (var group in labels.SelectMany(p => p.Albums).GroupBy(n => n, Names).OrderBy(g => g.Key))
            AddGroup(group, "album", "UI.AlbumLabel");
        foreach (var group in labels.SelectMany(p => p.Tags).GroupBy(n => n, Names).OrderBy(g => g.Key))
            AddGroup(group, "tag", "UI.TagLabel");
        Removals = items.ToArray();

        void AddGroup(IGrouping<string, string> group, string kind, string prefix)
        {
            var scope = new LibraryScope(kind, group.Key);
            items.Add(new($"{Txt.Get(prefix)}{group.Key} ({group.Count()})", new RelayCommand(() => Detach(scope))));
        }
    }

    /// <summary>Usuwa wyłącznie wskazane przypisanie, także przy mieszanym zaznaczeniu.</summary>
    private void Detach(LibraryScope target)
    {
        try
        {
            var photos = selection().Where(photo =>
            {
                var p = store.Get(photo.Path);
                return target.Kind switch
                {
                    "favorites" => p.Favorite,
                    "album" => p.Albums.Contains(target.Value, Names),
                    "tag" => p.Tags.Contains(target.Value, Names),
                    _ => false
                };
            }).ToArray();
            if (photos.Length == 0) { RefreshRemovals(); return; }
            store.Update(photos.Select(p => p.Path).ToArray(), p => target.Kind switch
            {
                "favorites" => p with { Favorite = false },
                "album" => p with { Albums = SetName(p.Albums, target.Value, false) },
                "tag" => p with { Tags = SetName(p.Tags, target.Value, false) },
                _ => p
            });
            foreach (var photo in photos) RefreshBadge(photo);
            RefreshChoices();
            Message = Txt.Get("Message.DetachedCount", photos.Length);
            if (matches != null && photos.Any(p => !matches(store.Get(p.Path)))) reload();
        }
        catch (Exception ex) { Message = ex.Message; }
    }

    private void RefreshChoices()
    {
        var tagValue = Tag;
        var albumValue = Album;
        OnPropertyChanged(nameof(Tags));
        OnPropertyChanged(nameof(Albums));
        Tag = tagValue;
        Album = albumValue;
        RefreshSelection();
        ChoicesChanged?.Invoke();
    }

    /// <summary>Zmienia zakres galerii bez modyfikowania zaznaczenia w drzewie.</summary>
    private void Scope(string caption, Func<PhotoLabels, bool>? predicate, LibraryScope? scope = null)
    {
        CurrentScope = scope;
        matches = predicate;
        Title = caption;
        OnPropertyChanged(nameof(Active));
        Message = store.Error ?? "";
    }

    internal void Reset() => Scope("", null);

    [RelayCommand]
    private void Show(string kind)
    {
        if (SelectScope(new(kind, kind == "album" ? Album : Tag, RatingIndex + 1))) reload();
    }

    /// <summary>Ustawia zakres przed wspólnym odczytem biblioteki i kryteriów wyszukiwania.</summary>
    internal bool SelectScope(LibraryScope choice)
    {
        var kind = choice.Kind;
        try
        {
            switch (kind)
            {
                case "favorites": Scope(Txt.Get("UI.Favorites"), p => p.Favorite, new(kind)); break;
                case "rating":
                    int rating = choice.Rating;
                    if (rating is < 1 or > 5) throw new ArgumentException(Txt.Get("Message.ChooseARatingFrom1To"));
                    RatingIndex = rating - 1;
                    Scope(Txt.Get("Message.Rating0", rating), p => p.Rating == rating, new(kind, Rating: rating));
                    break;
                case "tag":
                    var t = PhotoLibrary.Label(choice.Value);
                    Tag = t;
                    Scope(Txt.Get("UI.TagLabel") + t, p => p.Tags.Contains(t, Names), new(kind, t));
                    break;
                case "album":
                    var a = PhotoLibrary.Label(choice.Value);
                    if (!Albums.Contains(a, Names)) throw new ArgumentException(Txt.Get("Message.ChooseAnExistingAlbum"));
                    Album = a;
                    Scope(Txt.Get("UI.AlbumLabel") + a, p => p.Albums.Contains(a, Names), new(kind, a));
                    break;
                default: Reset(); break;
            }
            return true;
        }
        catch (ArgumentException ex) { Message = ex.Message; return false; }
    }

    /// <summary>Dodaje albo odejmuje jedną nazwę bez utraty pozostałych przypisań.</summary>
    private static string[] SetName(string[] values, string name, bool add)
    {
        var value = PhotoLibrary.Label(name);
        return add ? values.Append(value).Distinct(Names).ToArray() : values.Where(x => !Names.Equals(x, value)).ToArray();
    }

    /// <summary>Przypisuje tag z menu do bieżącego zaznaczenia bez zmiany tekstu w panelu.</summary>
    [RelayCommand]
    private void AssignTag(string tag) => AssignDrop(new("tag", tag), selection().Select(p => p.Path).ToArray());

    /// <summary>Dodaje zaznaczenie do istniejącego albumu bez zmiany albumu wybranego w panelu.</summary>
    [RelayCommand]
    private void AssignAlbum(string album) => AssignDrop(new("album", album), selection().Select(p => p.Path).ToArray());

    /// <summary>Ponowne dodanie do ulubionych zachowuje serduszko.</summary>
    [RelayCommand]
    private void AddFavorites() => AssignDrop(new("favorites"), selection().Select(p => p.Path).ToArray());

    /// <summary>Dodaje oznaczenia bez przełączania serca ani usuwania wcześniejszych przypisań do albumów.</summary>
    internal bool AssignDrop(LibraryScope target, string[] paths)
    {
        try
        {
            Func<PhotoLabels, PhotoLabels>? assign = target.Kind switch
            {
                "favorites" => p => p with { Favorite = true },
                "album" when Albums.Contains(target.Value, Names) =>
                    p => p with { Albums = SetName(p.Albums, target.Value, true) },
                "tag" when Tags.Contains(target.Value, Names) =>
                    p => p with { Tags = SetName(p.Tags, target.Value, true) },
                "rating" when UsedRatings.Contains(target.Rating) => p => p with { Rating = target.Rating },
                _ => null
            };
            if (assign == null) return false;
            var files = paths.ToHashSet(Names);
            store.Update(files.ToArray(), assign);
            foreach (var photo in gallery.Photos.Where(p => files.Contains(p.Path)))
                RefreshBadge(photo);
            if (target.Kind is "rating" or "favorites") RefreshChoices();
            else RefreshSelection();
            Message = Txt.Get("Message.PhotosLabeled0", files.Count);
            if (CurrentScope == target || (target.Kind == "rating" && CurrentScope?.Kind == "rating")) reload();
            return true;
        }
        catch (Exception ex)
        {
            Message = ex.Message;
            dialogs.Show(new(Txt.Get("Message.LibraryUpdateFailed"), ex.Message, error: true));
            return false;
        }
    }

    /// <summary>Wspólna ocena i operacje na całym zaznaczeniu, z pojedynczym zapisem JSON.</summary>
    [RelayCommand]
    private void Mark(string action)
    {
        try
        {
            var photos = selection();
            bool favorite = !photos.All(p => store.Get(p.Path).Favorite);
            store.Update(photos.Select(p => p.Path).ToArray(), p => action switch
            {
                "heart" => p with { Favorite = favorite },
                "tag+" or "tag-" => p with { Tags = SetName(p.Tags, Tag, action == "tag+") },
                "album+" or "album-" => p with { Albums = SetName(p.Albums, Album, action == "album+") },
                _ => p with { Rating = int.Parse(action) }
            });
            foreach (var photo in photos) RefreshBadge(photo);
            RefreshChoices();
            Message = Txt.Get("Message.PhotosLabeled0", photos.Length);
            if (matches != null && photos.Any(p => !matches(store.Get(p.Path)))) reload();
        }
        catch (Exception ex) { Message = ex.Message; }
    }

    /// <summary>Tworzy, przemianowuje lub usuwa album bez zmian w zdjęciach na dysku.</summary>
    [RelayCommand]
    private void Manage(string action)
    {
        try
        {
            string? oldName = action == "create" ? null : PhotoLibrary.Label(Album);
            string? name = action == "delete" ? null : PhotoLibrary.Label(action == "create" ? Album : NewAlbum);
            if (oldName != null && !Albums.Contains(oldName, Names)) throw new ArgumentException(Txt.Get("Message.ChooseAnExistingAlbum"));
            if (name == null && dialogs.Show(new(Txt.Get("Message.DeleteAlbum"), Txt.Get("Message.Album0WillBeRemovedFrom", oldName),
                Txt.Get("UI.DeleteAlbum"), destructive: true)) != DialogChoice.Accept) return;
            store.EditAlbum(oldName, name);
            Album = name ?? "";
            NewAlbum = "";
            foreach (var photo in gallery.Photos) RefreshBadge(photo);
            RefreshChoices();
            if (oldName != null && CurrentScope is { Kind: "album" } scope && Names.Equals(scope.Value, oldName))
                Show(name == null ? "folder" : "album");
            Message = name == null ? Txt.Get("Message.AlbumRemoved") : Txt.Get("Message.SavedAlbum0", name);
        }
        catch (Exception ex) { Message = ex.Message; }
    }

    /// <summary>Po przywróceniu lub naprawie odświeża drzewo, oznaczenia i bieżący zakres.</summary>
    [RelayCommand]
    private void Recovery()
    {
        var model = new LibraryRecoveryViewModel(store, dialogs, BrokerIni.GetBroker().Filter);
        new View.LibraryRecoveryWindow { Owner = System.Windows.Application.Current.MainWindow, DataContext = model }.ShowDialog();
        if (!model.Changed) return;
        if (CurrentScope is { Kind: "album" } album && !Albums.Contains(album.Value, Names)) Reset();
        if (!Albums.Contains(Album, Names)) Album = "";
        foreach (var photo in gallery.Photos) RefreshBadge(photo);
        RefreshChoices();
        Message = Txt.Get("Message.LibraryRefreshed");
        if (gallery.IsFiltered) reload();
    }

    /// <summary>Wiąże zapisane oznaczenia z nowymi ścieżkami po operacjach plikowych.</summary>
    internal void Relocate(IEnumerable<(string From, string? To)> changes, bool folder = false)
    {
        try
        {
            store.Relocate(changes, folder);
            RefreshChoices();
        }
        catch (Exception ex)
        {
            dialogs.Show(new(Txt.Get("Message.LibraryUpdateFailed"), Txt.Get("Message.FileOperationCompleted") + ex.Message, error: true));
        }
    }
}
