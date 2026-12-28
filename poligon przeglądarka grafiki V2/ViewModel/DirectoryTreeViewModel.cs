using CommunityToolkit.Mvvm.ComponentModel;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Zarządza drzewem katalogów, zaznaczeniem i odtwarzaniem widoku po uruchomieniu.</summary>
public sealed partial class DirectoryTreeViewModel : ObservableObject, IDisposable
{
    /// <summary>Ustawienia katalogów i rozszerzeń obrazów.</summary>
    private readonly BrokerIni settings;
    /// <summary>Wspólne źródło anulowania skanów na czas życia drzewa.</summary>
    private CancellationTokenSource treeLifetime = new();

    /// <summary>Wiąże drzewo z ustawieniami użytkownika.</summary>
    internal DirectoryTreeViewModel(BrokerIni settings) => this.settings = settings;

    /// <summary>Węzły główne widoczne w panelu katalogów.</summary>
    public ObservableCollection<TreeModel> Tree { get; } = [];
    /// <summary>Węzeł wybrany w interfejsie lub <see langword="null"/> przed wyborem.</summary>
    [ObservableProperty] private TreeModel? selectedItem;

    /// <summary>Ścieżki korzeni odczytane z ustawień, bez pustych wpisów.</summary>
    public string[] Roots => settings.PathFolderTree.Split(';', StringSplitOptions.RemoveEmptyEntries);
    /// <summary>Określa, czy użytkownik nie dodał jeszcze żadnego katalogu.</summary>
    public bool FirstAdd => Roots.Length == 0;
    /// <summary>Ścieżka zapamiętana do odtworzenia zaznaczenia przy następnym uruchomieniu.</summary>
    internal string SelectedPath
    {
        get => settings.SelectedPathFolderTree;
        set
        {
            if (value != settings.SelectedPathFolderTree) settings.SelectedPathFolderTree = value;
        }
    }

    /// <summary>Zapisuje nowy korzeń i rozpoczyna skanowanie. Odrzuca pustą lub powtórzoną ścieżkę.</summary>
    /// <param name="folder">Ścieżka nowego korzenia.</param>
    /// <returns>Informacja o przyjęciu ścieżki. Skanowanie kończy się asynchronicznie.</returns>
    public bool AddRoot(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || Roots.Contains(folder, StringComparer.OrdinalIgnoreCase))
            return false;
        settings.PathFolderTree = string.Join(";", Roots.Append(folder));
        OnPropertyChanged(nameof(Roots));
        OnPropertyChanged(nameof(FirstAdd));
        _ = AddTreeAsync(folder, null, treeLifetime.Token);
        return true;
    }

    /// <summary>Aktualizuje zapisaną ścieżkę korzenia po zmianie nazwy na dysku.</summary>
    internal void RenameRoot(string source, string destination)
    {
        settings.PathFolderTree = string.Join(";", Roots.Select(path =>
            path.Equals(source, StringComparison.OrdinalIgnoreCase) ? destination : path));
        OnPropertyChanged(nameof(Roots));
    }

    /// <summary>Usuwa korzeń z widoku i ustawień, pozostawiając katalog na dysku.</summary>
    public void RemoveRoot(string folder)
    {
        settings.PathFolderTree = string.Join(";", Roots.Where(path =>
            !path.Equals(folder, StringComparison.OrdinalIgnoreCase)));
        var root = Tree.FirstOrDefault(node => node.Path.Equals(folder, StringComparison.OrdinalIgnoreCase));
        if (root != null) Tree.Remove(root);
        OnPropertyChanged(nameof(Roots));
        OnPropertyChanged(nameof(FirstAdd));
    }

    /// <summary>Wyszukuje węzeł po ścieżce we wszystkich drzewach.</summary>
    public TreeModel? Find(string path) =>
        Tree.Select(root => root.GetElementByPath(path)).FirstOrDefault(node => node != null);

    /// <summary>Anuluje skanowanie i zwalnia źródło tokenów.</summary>
    public void Dispose()
    {
        treeLifetime.Cancel();
        treeLifetime.Dispose();
    }

    /// <summary>Wczytuje zapisane korzenie po kolei i odtwarza zaznaczenie.</summary>
    internal async Task RefreshAsync()
    {
        OnPropertyChanged(nameof(Roots));
        OnPropertyChanged(nameof(FirstAdd));
        string path = SelectedItem?.Path ?? SelectedPath;
        treeLifetime.Cancel();
        treeLifetime.Dispose();
        treeLifetime = new();
        var token = treeLifetime.Token;
        SelectedItem = null;
        Tree.Clear();
        if (!settings.Filter.AllowsFolder(path)) SelectedPath = string.Empty;
        await BuildTreeAsync(path);
        if (!token.IsCancellationRequested && SelectedItem == null && SelectedPath == path)
            SelectedPath = string.Empty;
    }

    /// <summary>Odczytuje korzenie i próbuje odtworzyć zaznaczenie.</summary>
    internal async Task BuildTreeAsync(string? initialPath)
    {
        var token = treeLifetime.Token;
        foreach (var root in Roots)
        {
            if (token.IsCancellationRequested) break;
            await AddTreeAsync(root, initialPath, token);
        }
    }

    /// <summary>Skanuje katalog w tle. Przed dodaniem wyniku sprawdza, czy korzeń nadal jest potrzebny.</summary>
    private async Task AddTreeAsync(string path, string? initialPath, CancellationToken token)
    {
        try
        {
            var filter = settings.Filter;
            var root = await Task.Run(() => DirectoryService.ScanFolder(path, filter, token), token);
            if (!filter.Show(root)) return;
            if (token.IsCancellationRequested || !Roots.Contains(path, StringComparer.OrdinalIgnoreCase) ||
                Tree.Any(item => item.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) return;
            if (SelectedItem == null && !string.IsNullOrEmpty(initialPath))
            {
                var selected = root.Path.Equals(initialPath, StringComparison.OrdinalIgnoreCase)
                    ? root : root.GetElementByPath(initialPath);
                if (selected != null)
                {
                    SelectedItem = selected;
                    selected.IsSelected = true;
                    for (var parent = selected.Parent; parent != null; parent = parent.Parent)
                        parent.IsExpanded = true;
                }
            }
            Tree.Add(root);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { Debug.WriteLine($"Drzewo {path}: {ex}"); }
    }
}
