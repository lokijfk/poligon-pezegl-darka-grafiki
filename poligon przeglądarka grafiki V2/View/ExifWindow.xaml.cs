using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Okno lokalizacji i metadanych wspólne dla galerii i pełnego ekranu.</summary>
public partial class ExifWindow : Window
{
    private bool saved;
    internal ExifWindow(ExifEditorViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        model.Completed += () => { saved = true; DialogResult = true; };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!saved && DataContext is ExifEditorViewModel { Available: false }) e.Cancel = true;
    }
}
