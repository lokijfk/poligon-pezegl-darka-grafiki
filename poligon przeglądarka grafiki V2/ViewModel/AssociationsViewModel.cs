using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.Diagnostics;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Oddziela wybór w panelu, zapisaną rejestrację i aplikację domyślną Windows.</summary>
public sealed partial class AssociationRow : ObservableObject
{
    private readonly Action changed;
    public string Extension { get; }
    public bool Registered { get; }
    public bool IsDefault { get; }
    public string ApplicationName { get; }
    public string Details { get; }
    public string State => Txt.Get(IsDefault ? "UI.PoligonDefault" : Registered ? "UI.OtherDefault" : "UI.Unregistered");
    [ObservableProperty] private bool selected;
    partial void OnSelectedChanged(bool value) => changed();

    internal AssociationRow(ImageAssociations.Entry entry, ImageAssociations source, Action changed)
    {
        this.changed = changed;
        Extension = entry.Extension;
        selected = Registered = entry.Enabled;
        IsDefault = entry.IsDefault;
        ApplicationName = entry.AppName ?? source.Describe(entry.Current);
        Details = Txt.Get("Message.FileAssociationDetails", Extension, ApplicationName,
            entry.Previous == null ? "—" : source.Describe(entry.Previous)) + Environment.NewLine +
            Txt.Get("Message.Progid0Backup1", entry.Current, entry.Previous ?? "—");
    }
}

/// <summary>Rejestruje rozszerzenia w HKCU. Użytkownik wybiera program domyślny w oknie Windows.</summary>
public sealed partial class AssociationsViewModel : ObservableObject
{
    private readonly ImageAssociations source;
    private readonly Action<string> launch;
    internal AssociationsViewModel(ImageAssociations source, Action<string>? launch = null)
    {
        this.source = source;
        this.launch = launch ?? (uri => Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }));
    }

    [ObservableProperty] private AssociationRow[] rows = [];
    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool busy;
    private bool registered;
    public bool Ready => !Busy && Rows.Length > 0;
    public bool Pending => Rows.Any(r => r.Selected != r.Registered);
    public bool CanOpen => Ready && !Pending && registered && Rows.Any(r => r.Registered);

    private void NotifyState()
    {
        OnPropertyChanged(nameof(Ready));
        OnPropertyChanged(nameof(Pending));
        OnPropertyChanged(nameof(CanOpen));
    }

    private void SelectionChanged()
    {
        Status = Txt.Get(Pending ? "UI.RegisterFirst" : "UI.AssociationHint");
        NotifyState();
    }

    [RelayCommand]
    private void SelectFormats(string selection)
    {
        foreach (var row in Rows) row.Selected = selection == "all";
    }

    /// <summary>Przy powrocie z Windows zachowuje niezapisane zmiany użytkownika.</summary>
    internal async Task LoadAsync(bool preserve = true)
    {
        if (Busy) return;
        var edits = Rows.Where(r => preserve && r.Selected != r.Registered)
            .ToDictionary(r => r.Extension, r => r.Selected);
        Busy = true;
        NotifyState();
        Status = Txt.Get("UI.Loading");
        try
        {
            await ReadAsync();
            foreach (var row in Rows)
                if (edits.TryGetValue(row.Extension, out bool selected)) row.Selected = selected;
            SelectionChanged();
        }
        catch (Exception ex) { Rows = []; Status = ex.Message; }
        finally { Busy = false; NotifyState(); }
    }

    private async Task ReadAsync()
    {
        var entries = await Task.Run(source.List);
        registered = source.RegisteredForUser;
        Rows = entries.Select(entry => new AssociationRow(entry, source, SelectionChanged)).ToArray();
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync(false);

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!Ready) return;
        var selected = Rows.Where(r => r.Selected).Select(r => r.Extension).ToHashSet();
        Busy = true;
        NotifyState();
        Status = Txt.Get("UI.Loading");
        try
        {
            string target = InstallationService.Target;
            string exe = ProfileInstallation.Installed(target)
                ? Path.Combine(target, BrokerFile.GetProjectName + ".exe") : Environment.ProcessPath ?? "";
            var blocked = await Task.Run(() => source.Apply(selected, exe));
            ImageAssociations.SHChangeNotify(0x08000000, 0, 0, 0);
            await ReadAsync();
            Status = blocked.Length != 0 ? Txt.Get("Message.Kept0ChooseAnotherApplicationIn", string.Join(", ", blocked))
                : Txt.Get(registered ? "Message.SavedOpenWindowsSettingsToChange" : "UI.AssociationHint");
        }
        catch (Exception ex)
        {
            registered = false;
            Status = Txt.Get("Message.CouldNotApplyAllChanges0", ex.Message);
        }
        finally { Busy = false; NotifyState(); }
    }

    /// <summary>Windows 11 otwiera kartę Poligonu. Starszy system udostępnia listę aplikacji.</summary>
    [RelayCommand]
    private void OpenDefaults()
    {
        if (!CanOpen) return;
        try
        {
            bool direct = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
            try { launch(ImageAssociations.SettingsUri(direct)); }
            catch (System.ComponentModel.Win32Exception) when (direct) { launch(ImageAssociations.SettingsUri(false)); }
        }
        catch (Exception ex) { Status = ex.Message; }
    }
}
