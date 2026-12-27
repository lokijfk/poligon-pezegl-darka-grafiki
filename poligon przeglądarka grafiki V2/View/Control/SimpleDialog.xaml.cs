
using System.Windows.Controls;


namespace poligon_pezeglądarka_grafiki.View.Control;


public partial class SimpleDialog : UserControl
{
    public SimpleDialog()
    {
        InitializeComponent();
    }

    public string WindowName { get; private set; } = string.Empty;
    public string Hint { get; private set; } = string.Empty;
    public string ReturnName { get; set; } = string.Empty;


}
