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
        0 => "Brak dopasowania. Wskaż plik.",
        1 => "Sprawdź ścieżkę",
        _ => "Kilka plików. Wybierz właściwy."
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
        status = store.Error ?? "Wybierz nowy katalog zdjęć, aby wyszukać brakujące pliki w nim i jego podkatalogach.";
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
                Title = "Zapisz nową kopię biblioteki", InitialDirectory = BackupFolder,
                FileName = $"biblioteka-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                Filter = "Biblioteka Poligon (*.json)|*.json", DefaultExt = ".json", OverwritePrompt = false
            };
            if (dialog.ShowDialog() != true) return;
            store.Export(dialog.FileName);
            Status = "Zapisano kopię: " + dialog.FileName;
        }
        catch (Exception ex) { Status = "Nie zapisano kopii. " + ex.Message; }
    }

    [RelayCommand]
    private void Import()
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = "Przywróć bibliotekę z kopii", Filter = "Biblioteka Poligon (*.json)|*.json",
                InitialDirectory = Directory.Exists(BackupFolder) ? BackupFolder : ""
            };
            if (dialog.ShowDialog() == true) Restore(dialog.FileName);
        }
        catch (Exception ex) { Status = "Nie otwarto kopii. " + ex.Message; }
    }

    internal void Restore(string file)
    {
        try
        {
            if (dialogs.Show(new("Przywrócić bibliotekę?",
                $"Kopia zastąpi wszystkie oznaczenia i albumy. Bieżący plik zostanie zabezpieczony. Zdjęcia pozostaną bez zmian.\n\n{file}",
                "Przywróć", destructive: true)) != DialogChoice.Accept) return;
            string? backup = store.Restore(file);
            Changed = true;
            Rows = [];
            Status = "Przywrócono bibliotekę." + (backup == null ? "" : " Poprzedni stan: " + backup);
        }
        catch (Exception ex) { Status = "Nie przywrócono biblioteki. " + ex.Message; }
    }

    [RelayCommand]
    private void Browse()
    {
        var dialog = new OpenFolderDialog { Title = "Gdzie znajdują się teraz zdjęcia?" };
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
        Status = "Sprawdzanie ścieżek i wyszukiwanie zdjęć…";
        try
        {
            string root = Folder;
            var found = await Task.Run(() => store.Locate(root, filter, token), token);
            token.ThrowIfCancellationRequested();
            Rows = found.Select(item => new RecoveryRow(item)).ToArray();
            Status = Rows.Length == 0 ? "Nie znaleziono brakujących powiązań." :
                $"Brakujące zdjęcia: {Rows.Length}. Znaleziono po nazwie: {Rows.Count(r => r.Candidates.Length > 0)}. Sprawdź propozycje przed zapisem.";
        }
        catch (OperationCanceledException) { Status = "Przerwano wyszukiwanie."; }
        catch (Exception ex) { Status = "Nie ukończono wyszukiwania. " + ex.Message; }
    }

    [RelayCommand]
    private void Choose(RecoveryRow row)
    {
        var dialog = new OpenFileDialog { Title = "Wskaż przeniesione zdjęcie", InitialDirectory = Folder };
        if (dialog.ShowDialog() != true) return;
        if (!filter.AllowsFolder(Path.GetDirectoryName(dialog.FileName)!) || !filter.AllowsFile(dialog.FileName))
        {
            Status = "Wybrany plik jest wykluczony lub ma nieobsługiwane rozszerzenie.";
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
            Status = "Zaznacz powiązania i wskaż plik dla każdego zaznaczonego wiersza.";
            return;
        }
        if (dialogs.Show(new("Zapisać nowe ścieżki?",
            $"Liczba powiązań: {selected.Length}. Sprawdź, czy pliki o tych samych nazwach są właściwymi zdjęciami. Program utworzy kopię biblioteki. Zdjęcia pozostaną na miejscu.",
            "Zapisz powiązania")) != DialogChoice.Accept) return;
        try
        {
            store.Repair(selected.Select(r => (r.Original, r.Target!)).ToArray());
            Changed = true;
            Rows = Rows.Where(r => !r.Approved).ToArray();
            Status = $"Naprawiono powiązania: {selected.Length}. Pozostało: {Rows.Length}. Kopia w folderze {BackupFolder}";
        }
        catch (Exception ex) { Status = "Nie zmieniono powiązań. " + ex.Message; }
    }
}
