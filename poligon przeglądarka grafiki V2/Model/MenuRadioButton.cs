

using CommunityToolkit.Mvvm.ComponentModel;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Opcja menu z wyborem jednej wartości w grupie.</summary>
public partial class MenuRadioButton : ObservableObject
{
    //przerobić na recodord? - nie może być observable wtedy, a public nie działą poprawnie z bindingiem

    /// <summary>Etykieta opcji.</summary>
    [ObservableProperty]
    private string _Name;

    /// <summary>Tłumaczenie etykiety jest niezależne od wartości sortowania zapisanej w INI.</summary>
    public string Caption => Name switch
    {
        "Format" => Txt.Get("UI.ExtensionColumn"), "Rating" => Txt.Get("UI.ListRating"),
        "Dimensions" => Txt.Get("UI.ListDimensions"), "Taken" => Txt.Get("UI.ListTaken"),
        "Nazwa" => Txt.Get("UI.Name"), "Data" => Txt.Get("UI.Date"), "Wielkość" => Txt.Get("UI.Size"),
        "Rosnąco" => Txt.Get("UI.Ascending"), "Malejąco" => Txt.Get("UI.Descending"), _ => Name
    };

    internal void RefreshCaption() => OnPropertyChanged(nameof(Caption));

    /// <summary>Stan zaznaczenia.</summary>
    [ObservableProperty]
    private bool _IsChecked;
    /// <summary>Grupa opcji wykluczających się wzajemnie.</summary>
    public string Grupa;
    
    /// <summary>Tworzy opcję z początkowym stanem zaznaczenia.</summary>
    public MenuRadioButton(string Name, bool IsChecekd, string GR)
    {
        this.Name = Name;
        this.IsChecked = IsChecekd;        
        this.Grupa = GR;
    }
}
