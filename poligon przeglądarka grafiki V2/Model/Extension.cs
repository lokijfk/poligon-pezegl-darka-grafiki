

using CommunityToolkit.Mvvm.ComponentModel;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Opis skojarzenia rozszerzenia pliku z aplikacją.</summary>
public partial class Extension : ObservableObject
{
    /// <summary>Nazwa rozszerzenia.</summary>
    [ObservableProperty]
    private string name;
    /// <summary>Opis typu pliku.</summary>
    public string Description;
    /// <summary>Ścieżka ikony typu pliku.</summary>
    public string IconPath;
    /// <summary>Stan skojarzenia z aplikacją.</summary>
    [ObservableProperty]
    private bool isLinked;
    /// <summary>Tworzy opis rozszerzenia.</summary>
    public Extension(string name, string description, string iconPath)
    {
        Name = name;
        Description = description;
        IconPath = iconPath;
    }

}
