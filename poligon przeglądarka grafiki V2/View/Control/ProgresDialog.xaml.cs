
using System.Windows.Controls;


namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Okno postępu operacji na plikach.</summary>
public partial class ProgresDialog : UserControl
{
    /// <summary>Inicjuje kontrolki postępu.</summary>
    public ProgresDialog()
    {
        InitializeComponent();
    }

    /// <summary>Tytuł operacji.</summary>
    public string WindowName { get; set; } = "Copy or Move";
    /// <summary>Dodatkowa wskazówka dla użytkownika.</summary>
    public string Hint { get; set; } = string.Empty;

    /// <summary>Tekst z liczbą plików do skopiowania.</summary>
    public string FilesToCopy { get; set; } = "0";
    /// <summary>Tekst z liczbą skopiowanych plików.</summary>
    public string FilesCopy { get; set;} = "0";

    /// <summary>Opis bieżącego postępu.</summary>
    public string ProgressText { get; set; } = string.Empty;
}
