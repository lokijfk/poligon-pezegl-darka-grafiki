using CommunityToolkit.Mvvm.ComponentModel;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class DirectoryTreeViewModel : ObservableObject, IDisposable
{
    private readonly BrokerIni settings;
    private readonly CancellationTokenSource treeLifetime = new();

    internal DirectoryTreeViewModel(BrokerIni settings) => this.settings = settings;

    public ObservableCollection<TreeModel> Tree { get; } = [];
    [ObservableProperty] private TreeModel? selectedItem;

    private string[] Roots => settings.PathFolderTree.Split(';', StringSplitOptions.RemoveEmptyEntries);
    public bool FirstAdd => Roots.Length == 0;
    internal string SelectedPath
    {
        get => settings.SelectedPathFolderTree;
        set
        {
            if (value != settings.SelectedPathFolderTree) settings.SelectedPathFolderTree = value;
        }
    }

    public bool AddRoot(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || Roots.Contains(folder, StringComparer.OrdinalIgnoreCase))
            return false;
        settings.PathFolderTree = string.Join(";", Roots.Append(folder));
        OnPropertyChanged(nameof(FirstAdd));
        _ = AddTreeAsync(folder, null, treeLifetime.Token);
        return true;
    }

    internal void RenameRoot(string source, string destination) =>
        settings.PathFolderTree = string.Join(";", Roots.Select(path =>
            path.Equals(source, StringComparison.OrdinalIgnoreCase) ? destination : path));

    public void RemoveRoot(string folder)
    {
        settings.PathFolderTree = string.Join(";", Roots.Where(path =>
            !path.Equals(folder, StringComparison.OrdinalIgnoreCase)));
        var root = Tree.FirstOrDefault(node => node.Path.Equals(folder, StringComparison.OrdinalIgnoreCase));
        if (root != null) Tree.Remove(root);
        OnPropertyChanged(nameof(FirstAdd));
    }

    public TreeModel? Find(string path) =>
        Tree.Select(root => root.GetElementByPath(path)).FirstOrDefault(node => node != null);

    public void Dispose()
    {
        treeLifetime.Cancel();
        treeLifetime.Dispose();
    }

    internal async Task BuildTreeAsync(string? initialPath)
    {
        var token = treeLifetime.Token;
        foreach (var root in Roots)
        {
            if (token.IsCancellationRequested) break;
            await AddTreeAsync(root, initialPath, token);
        }
    }

    private async Task AddTreeAsync(string path, string? initialPath, CancellationToken token)
    {
        try
        {
            var extensions = settings.ImageExtensions;
            var root = await Task.Run(() => DirectoryService.ScanFolder(path, extensions, token), token);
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
