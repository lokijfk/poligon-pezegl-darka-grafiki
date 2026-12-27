
using System.Windows.Controls;


namespace poligon_pezeglądarka_grafiki.View.Control;


/// <summary>Formularz wprowadzania nazwy.</summary>
public partial class SimpleDialog : UserControl
{
    /// <summary>Inicjuje kontrolki formularza.</summary>
    public SimpleDialog()
    {
        InitializeComponent();
    }

    /// <summary>Tytuł okna.</summary>
    public string WindowName { get; private set; } = string.Empty;
    /// <summary>Podpowiedź dla pola tekstowego.</summary>
    public string Hint { get; private set; } = string.Empty;
    /// <summary>Nazwa przekazywana po zamknięciu formularza.</summary>
    public string ReturnName { get; set; } = string.Empty;


}
