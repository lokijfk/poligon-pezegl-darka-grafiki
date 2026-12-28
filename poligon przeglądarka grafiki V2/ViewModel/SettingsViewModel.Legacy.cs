using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class SettingsViewModel
{
    public string LegacyFolder => LegacyInstallation.Folder;

    /// <summary>Import wymaga potwierdzenia, ponieważ zmienia część ustawień V2.</summary>
    [RelayCommand]
    private async Task ImportV1Async()
    {
        string title = Txt.Get("UI.ImportV1");
        try
        {
            if (!System.IO.File.Exists(LegacyInstallation.Ini))
                throw new InvalidOperationException(Txt.Get("Message.NoV1Settings"));
            if (dialogs.Show(new(title, Txt.Get("Message.ImportV1Confirm", LegacyInstallation.Ini), title)) != DialogChoice.Accept) return;
            string backup = settings.ImportV1(LegacyInstallation.Ini);
            await RefreshSavedAsync(true);
            FilterStatus = "";
            dialogs.Show(new(title, Txt.Get("Message.LegacyDone", backup)));
        }
        catch (Exception ex) { dialogs.Show(new(title, ex.Message, error: true)); }
    }

    /// <summary>Oddziela usunięcie starego wydania od odinstalowania V2.</summary>
    [RelayCommand]
    private void RemoveV1()
    {
        string title = Txt.Get("UI.RemoveV1");
        try
        {
            LegacyInstallation.Verify();
            if (dialogs.Show(new(title, Txt.Get("Message.RemoveV1Confirm", LegacyFolder), title, destructive: true)) != DialogChoice.Accept) return;
            string backup = LegacyInstallation.Remove();
            dialogs.Show(new(title, Txt.Get("Message.LegacyDone", backup)));
        }
        catch (Exception ex) { dialogs.Show(new(title, ex.Message, error: true)); }
    }
}
