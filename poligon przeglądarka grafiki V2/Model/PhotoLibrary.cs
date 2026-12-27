using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Oznaczenia jednego zdjęcia. Ocena zero oznacza brak oceny.</summary>
internal sealed record PhotoLabels([property: JsonRequired] bool Favorite, [property: JsonRequired] int Rating,
    [property: JsonRequired] string[] Tags, [property: JsonRequired] string[] Albums)
{
    internal static readonly PhotoLabels Empty = new(false, 0, [], []);
    internal bool IsEmpty => !Favorite && Rating == 0 && Tags.Length == 0 && Albums.Length == 0;
    internal string Badge => string.Join("  ", new[] { Favorite ? "♥" : "", Rating > 0 ? $"★ {Rating}" : "",
        Tags.Length > 0 ? "#" : "", Albums.Length > 0 ? "▣" : "" }.Where(s => s.Length > 0));
}

/// <summary>Osobista biblioteka. Zapisuje tylko ścieżki i oznaczenia, nigdy dane obrazów.</summary>
internal sealed partial class PhotoLibrary
{
    internal static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Poligon", "GrafikaV2", "biblioteka.json");
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private readonly string path;
    private sealed class Data
    {
        [JsonRequired] public int Version { get; set; } = 1;
        [JsonRequired] public List<string> Albums { get; set; } = [];
        [JsonRequired] public Dictionary<string, PhotoLabels> Photos { get; set; } = new(Names);
    }

    private Data data = new();
    internal IEnumerable<string> Albums => data.Albums.Order(Names);
    internal int FavoriteCount => data.Photos.Values.Count(p => p.Favorite);
    /// <summary>Oceny przypisane przynajmniej jednemu zdjęciu. Zero oznacza brak oceny.</summary>
    internal IEnumerable<int> UsedRatings => data.Photos.Values.Select(p => p.Rating)
        .Where(rating => rating > 0).Distinct().Order();
    internal IEnumerable<string> Tags => data.Photos.Values.SelectMany(p => p.Tags).Distinct(Names).Order(Names);
    internal string? Error { get; private set; }

    internal PhotoLibrary(string path)
    {
        this.path = path;
        try { data = Read(); }
        catch (Exception ex) { Error = Txt.Get("Message.CouldNotReadTheLibrary0", ex.Message); }
    }

    internal PhotoLabels Get(string file) => data.Photos.GetValueOrDefault(
        file.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar), PhotoLabels.Empty);
    internal string[] Select(Func<PhotoLabels, bool> matches) =>
        data.Photos.Where(pair => matches(pair.Value)).Select(pair => pair.Key).ToArray();

    /// <summary>Uszkodzony lub nieznany format nie może zostać zastąpiony pustą biblioteką.</summary>
    private Data Read() => File.Exists(path) ? ReadFile(path) : new();

    private static readonly JsonSerializerOptions StrictJson = new() { AllowDuplicateProperties = false };

    private static Data ReadFile(string file)
    {
        using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var loaded = JsonSerializer.Deserialize<Data>(input, StrictJson);
        if (loaded?.Version != 1 || loaded.Photos == null || loaded.Albums == null ||
            loaded.Albums.Any(string.IsNullOrWhiteSpace) || loaded.Photos.Any(p =>
                !Path.IsPathFullyQualified(p.Key) || p.Value == null || p.Value.Rating is < 0 or > 5 ||
                p.Value.Tags == null || p.Value.Albums == null || p.Value.Tags.Any(string.IsNullOrWhiteSpace)
                || p.Value.Albums.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidDataException(Txt.Get("Message.InvalidLibraryFormat") + file);
        var albums = loaded.Albums.ToHashSet(Names);
        if (albums.Count != loaded.Albums.Count || loaded.Photos.Values.Any(p => p.Albums.Any(a => !albums.Contains(a))))
            throw new InvalidDataException(Txt.Get("Message.InconsistentAlbumListInTheLibrary"));
        loaded.Photos = loaded.Photos.ToDictionary(p => Path.GetFullPath(p.Key), p => p.Value, Names);
        return loaded;
    }

    /// <summary>Przed zapisem odczytuje najnowszy stan pod blokadą wspólną dla instancji aplikacji.</summary>
    private void Change(Action<Data> edit, bool repair = false)
    {
        using var guard = LockLibrary();
        var next = Read();
        edit(next);
        if (File.Exists(path)) BackupCurrent(repair ? SnapshotPath("przed-naprawa") : PreviousPath, !repair);
        Commit(next);
    }

    private void Commit(Data next)
    {
        SafeFiles.Write(path, stream => JsonSerializer.Serialize(stream, next));
        data = next;
        Error = null;
    }

    internal static string Label(string text)
    {
        string value = text?.Trim() ?? "";
        if (value.Length is 0 or > 80 || value.Any(char.IsControl))
            throw new ArgumentException(Txt.Get("Message.EnterANameBetween1And"));
        return value;
    }

    /// <summary>Łączy wszystkie zmiany zaznaczenia w jeden zapis na dysku.</summary>
    internal void Update(string[] files, Func<PhotoLabels, PhotoLabels> edit)
    {
        if (files.Length == 0) throw new ArgumentException(Txt.Get("Message.SelectAPhotoInTheGallery"));
        Change(next =>
        {
            foreach (string file in files.Select(f => Path.GetFullPath(f)).Distinct(Names))
            {
                var value = edit(next.Photos.GetValueOrDefault(file, PhotoLabels.Empty));
                if (value.Rating is < 0 or > 5) throw new ArgumentOutOfRangeException(nameof(value.Rating));
                foreach (var album in value.Albums)
                    if (!next.Albums.Contains(album, Names)) next.Albums.Add(Label(album));
                if (value.IsEmpty) next.Photos.Remove(file);
                else next.Photos[file] = value;
            }
        });
    }

    /// <summary>Tworzy pusty album lub zmienia nazwę we wszystkich przypisaniach. Brak nowej nazwy usuwa album.</summary>
    internal void EditAlbum(string? current, string? replacement)
    {
        string? name = replacement == null ? null : Label(replacement);
        Change(next =>
        {
            if (current != null && next.Albums.RemoveAll(a => Names.Equals(a, current)) == 0)
                throw new ArgumentException(Txt.Get("Message.ChooseAnExistingAlbum"));
            if (name != null)
            {
                if (next.Albums.Contains(name, Names)) throw new ArgumentException(Txt.Get("Message.AnAlbumWithThatNameAlready"));
                next.Albums.Add(name);
            }
            if (current == null) return;
            foreach (var pair in next.Photos.ToArray())
            {
                if (!pair.Value.Albums.Contains(current, Names)) continue;
                var albums = pair.Value.Albums.Where(a => !Names.Equals(a, current)).ToList();
                if (name != null) albums.Add(name);
                var updated = pair.Value with { Albums = albums.ToArray() };
                if (updated.IsEmpty) next.Photos.Remove(pair.Key);
                else next.Photos[pair.Key] = updated;
            }
        });
    }

    /// <summary>Aktualizuje tylko odwołania po udanych operacjach na plikach. Brak celu oznacza usunięcie.</summary>
    internal void Relocate(IEnumerable<(string From, string? To)> changes, bool folder = false)
    {
        if (!File.Exists(path)) return;
        using var guard = LockLibrary();
        var next = Read();
        bool changed = false;
        foreach (var (from, to) in changes)
        {
            string source = Path.GetFullPath(from);
            if (!folder)
            {
                if (!next.Photos.Remove(source, out var labels)) continue;
                changed = true;
                if (to != null) next.Photos[Path.GetFullPath(to)] = labels;
                continue;
            }
            string prefix = Path.TrimEndingDirectorySeparator(source) + Path.DirectorySeparatorChar;
            foreach (var key in next.Photos.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                var value = next.Photos[key];
                next.Photos.Remove(key);
                changed = true;
                if (to != null) next.Photos[Path.GetFullPath(Path.Combine(to, key[prefix.Length..]))] = value;
            }
        }
        if (!changed) { data = next; return; }
        BackupCurrent(PreviousPath, true);
        Commit(next);
    }
}
