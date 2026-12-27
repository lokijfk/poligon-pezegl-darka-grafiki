using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Propozycja powiązania. Zbieżność nazwy pliku nie oznacza zgody na zmianę.</summary>
public sealed partial class RecoveryRow : ObservableObject
{
    internal RecoveryRow(MissingPhoto item)
    {
        Original = item.Original;
        Candidates = item.Candidates;
        if (Candidates.Length == 1) target = Candidates[0];
    }

    public string Original { get; }
    [ObservableProperty] private string[] candidates;
    [ObservableProperty] private string? target;
    [ObservableProperty] private bool approved;
    public string Hint => Candidates.Length switch
    {
        0 => Txt.Get("Message.NoMatchSelectFile"),
        1 => Txt.Get("Message.CheckPath"),
        _ => Txt.Get("Message.MultipleFilesChooseTheCorrectOne")
    };

    partial void OnTargetChanged(string? value) => Approved = false;

    internal void Choose(string file)
    {
        if (!Candidates.Contains(file, StringComparer.OrdinalIgnoreCase))
        {
            Candidates = [file, .. Candidates];
            OnPropertyChanged(nameof(Hint));
        }
        Target = file;
        Approved = true;
    }
}

/// <summary>Tworzenie i przywracanie kopii oraz zatwierdzanie nowych ścieżek do zdjęć.</summary>
public sealed partial class LibraryRecoveryViewModel : ObservableObject
{
    private readonly PhotoLibrary store;
    private readonly IDialogService dialogs;
    private readonly BrowsingFilter filter;
    internal bool Changed { get; private set; }
    [ObservableProperty] private RecoveryRow[] rows = [];
    [ObservableProperty] private string status;
    [ObservableProperty] private string folder = "";

    internal LibraryRecoveryViewModel(PhotoLibrary store, IDialogService dialogs, BrowsingFilter filter)
    {
        this.store = store;
        this.dialogs = dialogs;
        this.filter = filter;
        status = store.Error ?? Txt.Get("Message.ChooseTheNewFolderToSearch");
    }

    public string BackupFolder => store.BackupFolder;

    [RelayCommand]
    private void Export()
    {
        try
        {
            Directory.CreateDirectory(BackupFolder);
            var dialog = new SaveFileDialog
            {
                Title = Txt.Get("Message.SaveANewLibraryBackup"), InitialDirectory = BackupFolder,
                FileName = $"biblioteka-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                Filter = "Biblioteka Poligon (*.json)|*.json", DefaultExt = ".json", OverwritePrompt = false
            };
            if (dialog.ShowDialog() != true) return;
            store.Export(dialog.FileName);
            Status = Txt.Get("Message.BackupSaved") + dialog.FileName;
        }
        catch (Exception ex) { Status = Txt.Get("Message.BackupNotSaved") + ex.Message; }
    }

    [RelayCommand]
    private void Import()
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = Txt.Get("Message.RestoreLibraryFromBackup"), Filter = "Biblioteka Poligon (*.json)|*.json",
                InitialDirectory = Directory.Exists(BackupFolder) ? BackupFolder : ""
            };
            if (dialog.ShowDialog() == true) Restore(dialog.FileName);
        }
        catch (Exception ex) { Status = Txt.Get("Message.CouldNotOpenBackup") + ex.Message; }
    }

    internal void Restore(string file)
    {
        try
        {
            if (dialogs.Show(new(Txt.Get("Message.RestoreLibrary"),
                Txt.Get("Message.TheBackupReplacesAllLabelsAnd", file),
                Txt.Get("UI.Restore"), destructive: true)) != DialogChoice.Accept) return;
            string? backup = store.Restore(file);
            Changed = true;
            Rows = [];
            Status = Txt.Get("Message.LibraryRestored") + (backup == null ? "" : Txt.Get("Message.PreviousState") + backup);
        }
        catch (Exception ex) { Status = Txt.Get("Message.LibraryNotRestored") + ex.Message; }
    }

    [RelayCommand]
    private void Browse()
    {
        var dialog = new OpenFolderDialog { Title = Txt.Get("Message.WhereAreThePhotosNow") };
        if (dialog.ShowDialog() != true) return;
        Folder = dialog.FolderName;
        ScanCommand.Execute(null);
    }

    /// <summary>Wyszukiwanie działa poza wątkiem okna. Przerwanie nie zmienia biblioteki.</summary>
    [RelayCommand(IncludeCancelCommand = true)]
    private async Task ScanAsync(CancellationToken token)
    {
        if (Folder.Length == 0) return;
        Rows = [];
        Status = Txt.Get("Message.CheckingPathsAndSearchingForPhotos");
        try
        {
            string root = Folder;
            var found = await Task.Run(() => store.Locate(root, filter, token), token);
            token.ThrowIfCancellationRequested();
            Rows = found.Select(item => new RecoveryRow(item)).ToArray();
            Status = Rows.Length == 0 ? Txt.Get("Message.NoMissingLinksFound") :
                Txt.Get("Message.MissingPhotos0FoundByName", Rows.Length, Rows.Count(r => r.Candidates.Length > 0));
        }
        catch (OperationCanceledException) { Status = Txt.Get("Message.SearchCancelled"); }
        catch (Exception ex) { Status = Txt.Get("Message.SearchIncomplete") + ex.Message; }
    }

    [RelayCommand]
    private void Choose(RecoveryRow row)
    {
        var dialog = new OpenFileDialog { Title = Txt.Get("Message.SelectMovedPhoto"), InitialDirectory = Folder };
        if (dialog.ShowDialog() != true) return;
        if (!filter.AllowsFolder(Path.GetDirectoryName(dialog.FileName)!) || !filter.AllowsFile(dialog.FileName))
        {
            Status = Txt.Get("Message.TheFileIsExcludedOrIts");
            return;
        }
        row.Choose(dialog.FileName);
    }

    /// <summary>Nie zaznacza niejednoznacznych dopasowań ani powtarzających się celów.</summary>
    [RelayCommand]
    private void SelectUnique()
    {
        foreach (var group in Rows.Where(r => r.Target != null).GroupBy(r => r.Target, StringComparer.OrdinalIgnoreCase))
            if (group.Count() == 1 && group.First().Candidates.Length == 1) group.First().Approved = true;
    }

    [RelayCommand]
    private void Repair()
    {
        var selected = Rows.Where(r => r.Approved).ToArray();
        if (selected.Length == 0 || selected.Any(r => r.Target == null))
        {
            Status = Txt.Get("Message.SelectLinksAndChooseAFile");
            return;
        }
        if (dialogs.Show(new(Txt.Get("Message.SaveNewPaths"),
            Txt.Get("Message.Links0CheckThatFilesWith", selected.Length),
            Txt.Get("UI.SaveLinks"))) != DialogChoice.Accept) return;
        try
        {
            store.Repair(selected.Select(r => (r.Original, r.Target!)).ToArray());
            Changed = true;
            Rows = Rows.Where(r => !r.Approved).ToArray();
            Status = Txt.Get("Message.RepairedLinks0Remaining1Backup", selected.Length, Rows.Length, BackupFolder);
        }
        catch (Exception ex) { Status = Txt.Get("Message.LinksUnchanged") + ex.Message; }
    }
}
