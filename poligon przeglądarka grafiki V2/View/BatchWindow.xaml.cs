using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Okno przygotowania i wykonania operacji grupowych.</summary>
public partial class BatchWindow : Window
{
    /// <summary>Inicjuje widok podglądu zmian.</summary>
    public BatchWindow() => InitializeComponent();

    /// <summary>Podczas pracy prosi o anulowanie i czeka na zakończenie zapisu.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (DataContext is not BatchViewModel { Busy: true } model) return;
        e.Cancel = true;
        model.CancelCommand.Execute(null);
    }
}
