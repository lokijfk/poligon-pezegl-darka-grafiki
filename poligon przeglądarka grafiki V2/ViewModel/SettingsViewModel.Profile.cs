using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.Diagnostics;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class SettingsViewModel
{
    [ObservableProperty] private bool installHint;
    public bool CanMigrate => ProfileInstallation.Current.CanMigrate;
    internal bool OpenAssociations { get; set; }
    public AssociationsViewModel Associations { get; } = new(ImageAssociations.ForCurrentUser());

    internal void OfferProfile()
    {
        RefreshCommands();
        InstallHint = canInstall && ProfileInstallation.Current.OfferOnce();
    }

    [RelayCommand]
    private void HideInstallHint() => InstallHint = false;

    [RelayCommand]
    private void MigrateProfile()
    {
        if (CanMigrate && !OtherInstance()) ChooseInstallation(true);
    }

    /// <summary>Przed zapisem pokazuje pełną ścieżkę. Wybrany katalog nadrzędny nigdy nie podlega zamianie.</summary>
    private void ChooseInstallation(bool migrate)
    {
        InstallHint = false;
        string title = Txt.Get(migrate ? "UI.MigrateProfile" : "UI.InstallInProfile");
        string path = ProfileInstallation.Current.Suggested;
        while (true)
        {
            string message = Txt.Get(migrate ? "UI.MigrateHint" : "UI.TargetHint") + "\n\n" + path;
            var choice = dialogs.Show(new(title, message, title, alternative: Txt.Get("UI.ChooseFolder")));
            if (choice == DialogChoice.Cancel) return;
            try
            {
                if (choice == DialogChoice.Accept)
                {
                    if (migrate && path.StartsWith(InstallPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        throw new IOException(Txt.Get("UI.InstallConflict") + " " + path);
                    MovingFilesUI(destination: ProfileInstallation.Destination(path));
                    return;
                }
                var picker = new OpenFolderDialog { Title = Txt.Get("UI.TargetHint"),
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) };
                if (picker.ShowDialog() != true) return;
                path = ProfileInstallation.Destination(picker.FolderName);
            }
            catch (Exception ex) { dialogs.Show(new(title, ex.Message, error: true)); }
        }
    }

    /// <summary>Przepina tylko wcześniejsze rejestracje Poligonu. Wybór aplikacji domyślnej pozostawia Windows.</summary>
    private void FinishInstallation(string exe, string target)
    {
        if (dialogs.Show(new(Txt.Get("UI.DesktopShortcut"), Txt.Get("UI.MakeShortcut"),
            Txt.Get("UI.DesktopShortcut"))) == DialogChoice.Accept) ShortcutCall();
        try
        {
            var service = ImageAssociations.ForCurrentUser();
            if (service.Retarget(exe))
                ImageAssociations.SHChangeNotify(0x08000000, 0, 0, 0);
        }
        catch (Exception ex) { dialogs.Show(new(Txt.Get("UI.FileAssociations"), ex.Message, error: true)); }
        var start = new ProcessStartInfo(exe) { WorkingDirectory = target };
        if (dialogs.Show(new(Txt.Get("UI.FileAssociations"), Txt.Get("UI.ChooseAssociations"),
            Txt.Get("UI.FileAssociations"))) == DialogChoice.Accept) start.ArgumentList.Add("--associations");
        Process.Start(start);
    }
}
