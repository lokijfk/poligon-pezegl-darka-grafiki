using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Input;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Okno pozostaje otwarte do zakończenia zapisu lub bezpiecznego zatrzymania.</summary>
public partial class TransferWindow : Window
{
    internal TransferWindow(TransferViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        ContentRendered += Start;
        async void Start(object? sender, EventArgs e)
        {
            ContentRendered -= Start;
            await model.RunAsync();
        }
        Closing += (_, e) =>
        {
            if (!model.Busy) return;
            e.Cancel = true;
            model.Cancel();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || !model.Busy) return;
            e.Handled = true;
            model.Cancel();
        };
    }

    private void Drag(object sender, MouseButtonEventArgs e) => DragMove();
}
