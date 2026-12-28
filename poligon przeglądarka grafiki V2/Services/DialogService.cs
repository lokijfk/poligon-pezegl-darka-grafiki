using poligon_pezeglądarka_grafiki.View;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Oddziela decyzję użytkownika od sposobu wyświetlenia komunikatu.</summary>
internal interface IDialogService
{
    DialogChoice Show(DialogViewModel model);
}

/// <summary>Otwiera modalne okno nad aktywnym widokiem, także nad edytorem.</summary>
internal sealed class DialogService : IDialogService
{
    public DialogChoice Show(DialogViewModel model)
    {
        var app = Application.Current;
        if (!app.Dispatcher.CheckAccess()) return app.Dispatcher.Invoke(() => Show(model));
        var owner = app.Windows.OfType<EditWindow>().FirstOrDefault(w => w.IsVisible)
            ?? app.Windows.OfType<Window>().FirstOrDefault(w => w is BatchWindow && w.IsVisible)
            ?? app.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? app.MainWindow;
        var dialog = new DecisionWindow { Owner = owner, DataContext = model };
        var result = DialogChoice.Cancel;
        void Complete(DialogChoice choice)
        {
            result = choice;
            dialog.Close();
        }
        model.Completed += Complete;
        try { dialog.ShowDialog(); }
        finally { model.Completed -= Complete; }
        return result;
    }
}
