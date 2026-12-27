using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Robocze pola panelu wyszukiwania. Dopiero polecenie wyszukania zmienia wyniki galerii.</summary>
public sealed partial class PhotoSearchViewModel : ObservableObject
{
    private readonly Action reload;
    internal SearchCriteria? Active { get; private set; }

    internal PhotoSearchViewModel(Action reload) => this.reload = reload;

    [ObservableProperty] private string name = "";
    [ObservableProperty] private bool recursive;
    [ObservableProperty] private bool duplicates;
    /// <summary>Ścieżka pozostaje niezależna od zaznaczenia po odświeżeniu galerii.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReferenceName), nameof(HasReference))]
    private string? referencePath;
    public string? ReferenceName => System.IO.Path.GetFileName(ReferencePath);
    public bool HasReference => ReferencePath != null;
    [ObservableProperty] private int similarityThreshold = 80;

    partial void OnDuplicatesChanged(bool value)
    {
        if (value) ReferencePath = null;
    }

    /// <summary>Wyszukiwanie wizualne i grupowanie identycznych plików są odrębnymi trybami.</summary>
    internal void FindSimilar(string path)
    {
        Duplicates = false;
        ReferencePath = path;
        Apply();
    }

    /// <summary>Przywraca zwykłe wyszukiwanie z pozostałymi warunkami formularza.</summary>
    [RelayCommand]
    private void RemoveReference()
    {
        ReferencePath = null;
        Apply();
    }
    [ObservableProperty] private DateTime? from;
    [ObservableProperty] private DateTime? to;
    [ObservableProperty] private string minSize = "";
    [ObservableProperty] private string maxSize = "";
    [ObservableProperty] private string minWidth = "";
    [ObservableProperty] private string maxWidth = "";
    [ObservableProperty] private string minHeight = "";
    [ObservableProperty] private string maxHeight = "";
    [ObservableProperty] private string error = "";

    /// <summary>Sprawdza zakres wprowadzony w polskich lub międzynarodowych ustawieniach regionalnych.</summary>
    private static int? Number(string value, int minimum)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (int.TryParse(value, out int n) && n >= minimum) return n;
        throw new ArgumentException($"Wpisz liczbę całkowitą od {minimum} lub pozostaw puste pole.");
    }

    /// <summary>Łączy wszystkie kryteria. Nieprawidłowy zakres nie usuwa poprzednich wyników.</summary>
    [RelayCommand]
    private void Apply()
    {
        Error = "";
        try
        {
            var query = new SearchCriteria(Name.Trim(), Recursive, Duplicates, From?.Date, To?.Date,
                Number(MinSize, 0) * 1024L, Number(MaxSize, 0) * 1024L, Number(MinWidth, 1),
                Number(MaxWidth, 1), Number(MinHeight, 1), Number(MaxHeight, 1),
                ReferencePath == null ? null : new VisualQuery(ReferencePath, SimilarityThreshold));
            if (query.From > query.To || query.MinBytes > query.MaxBytes ||
                query.MinWidth > query.MaxWidth || query.MinHeight > query.MaxHeight)
                throw new ArgumentException("Początek zakresu nie może być większy niż jego koniec.");
            Active = query == new SearchCriteria() ? null : query;
        }
        catch (ArgumentException ex) { Error = ex.Message; return; }
        reload();
    }

    /// <summary>Przywraca pola formularza bez zapisywania drugiego wpisu w historii.</summary>
    internal void Restore(SearchCriteria query)
    {
        Error = "";
        Name = query.Name;
        Recursive = query.Recursive;
        Duplicates = query.Duplicates;
        ReferencePath = query.Similar?.Path;
        if (query.Similar != null) SimilarityThreshold = query.Similar.Minimum;
        From = query.From;
        To = query.To;
        MinSize = (query.MinBytes / 1024).ToString() ?? "";
        MaxSize = (query.MaxBytes / 1024).ToString() ?? "";
        MinWidth = query.MinWidth.ToString() ?? "";
        MaxWidth = query.MaxWidth.ToString() ?? "";
        MinHeight = query.MinHeight.ToString() ?? "";
        MaxHeight = query.MaxHeight.ToString() ?? "";
        Active = query;
    }

    /// <summary>Porzuca filtry po zmianie katalogu, bez ponownego zlecania odczytu.</summary>
    internal void Reset()
    {
        Active = null;
        ReferencePath = null;
        Name = MinSize = MaxSize = MinWidth = MaxWidth = MinHeight = MaxHeight = Error = "";
        From = To = null;
        Recursive = Duplicates = false;
    }

    /// <summary>Przerywa wyszukiwanie i wraca do pełnego katalogu.</summary>
    [RelayCommand]
    private void Clear()
    {
        Reset();
        reload();
    }
}
