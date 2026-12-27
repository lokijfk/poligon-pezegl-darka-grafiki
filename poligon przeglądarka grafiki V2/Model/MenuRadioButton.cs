

using CommunityToolkit.Mvvm.ComponentModel;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Opcja menu z wyborem jednej wartości w grupie.</summary>
public partial class MenuRadioButton : ObservableObject
{
    //przerobić na recodord? - nie może być observable wtedy, a public nie działą poprawnie z bindingiem

    /// <summary>Etykieta opcji.</summary>
    [ObservableProperty]
    private string _Name;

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
