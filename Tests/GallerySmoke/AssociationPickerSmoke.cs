using System.Diagnostics;
using System.Windows;
using poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Opcjonalny test interaktywny. Po pokazaniu systemowego wyboru zamknij okno bez zatwierdzania.</summary>
internal static class AssociationPickerSmoke
{
    private static HashSet<int> OpenPickers() => Process.GetProcessesByName("OpenWith").Select(p =>
    {
        using (p) return p.Id;
    }).ToHashSet();

    internal static async Task RunAsync(MainWindowViewModel vm)
    {
        vm.SelectionChangedCommand.Execute("Settings");
        var settings = (FrameworkElement)vm.SelectedViewModel;
        await settings.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        ((System.Windows.Controls.Expander)settings.FindName("AssociationPanel")).IsExpanded = true;
        var panel = vm.Preferences.Associations;
        while (panel.Busy) await Task.Delay(50);
        var ext = panel.NextExtension ?? throw new Exception("Brak formatu do wyboru.");
        var before = OpenPickers();
        var check = Task.Run(async () =>
        {
            for (int i = 0; i < 80; i++)
            {
                await Task.Delay(100);
                foreach (var id in OpenPickers().Except(before))
                {
                    using var process = Process.GetProcessById(id);
                    if (process.MainWindowHandle == 0) continue;
                    Console.WriteLine($"Okno dla {ext}: {process.MainWindowTitle}");
                    if (!process.WaitForExit(60000)) throw new TimeoutException("Nie zamknięto wyboru Windows.");
                    return;
                }
            }
            throw new Exception("Nie wykryto okna OpenWith.");
        });
        await panel.ChooseCommand.ExecuteAsync(ext);
        await check;
        await panel.LoadAsync();
        while (panel.Busy) await Task.Delay(50);
        if (ext != panel.NextExtension) throw new Exception("Po anulowaniu zmieniło się skojarzenie.");
        Console.WriteLine("OK wybór Windows i anulowanie bez zmiany formatu " + ext);
    }
}
