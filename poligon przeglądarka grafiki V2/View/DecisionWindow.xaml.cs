using System.Windows;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Modalna prezentacja decyzji w motywie aplikacji.</summary>
public partial class DecisionWindow : Window
{
    /// <summary>Przygotowuje kontrolki okna.</summary>
    public DecisionWindow()
    {
        InitializeComponent();
        ContentRendered += (_, _) => CancelButton.Focus();
    }
}
