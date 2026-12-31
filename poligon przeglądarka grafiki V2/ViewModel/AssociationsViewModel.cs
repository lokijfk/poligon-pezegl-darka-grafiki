using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Stan grupy wynika z zaznaczeń jej formatów. Zmiany pozostają robocze do chwili zapisu.</summary>
public sealed partial class AssociationGroup : ObservableObject
{
    private readonly AssociationRow[] rows;
    public string Name { get; }
    public string Count => $"{rows.Count(r => r.Selected)} / {rows.Length}";
    public bool? Checked => rows.All(r => r.Selected) ? true : rows.Any(r => r.Selected) ? null : false;

    internal AssociationGroup(FormatGroup group, AssociationRow[] members)
    {
        rows = members;
        Name = Txt.Get("UI.Formats" + group);
        foreach (var row in rows) row.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(AssociationRow.Selected)) return;
            OnPropertyChanged(nameof(Checked));
            OnPropertyChanged(nameof(Count));
        };
    }

    [RelayCommand]
    private void Toggle()
    {
        bool value = Checked != true;
        foreach (var row in rows) row.Selected = value;
    }
}

/// <summary>Oddziela wybór w panelu, zapisaną rejestrację i aplikację domyślną Windows.</summary>
public sealed partial class AssociationRow : ObservableObject
{
    private readonly Action changed;
    public string Extension { get; }
    public AssociationGroup? Header { get; internal set; }
    public BitmapSource Icon { get; }
    public bool Registered { get; }
    public bool IsDefault { get; }
    public bool NeedsChoice => Registered && !IsDefault;
    public string ApplicationName { get; }
    public string Details { get; }
    public string State => Txt.Get(IsDefault ? "UI.PoligonDefault" : Registered ? "UI.OtherDefault" : "UI.Unregistered");
    [ObservableProperty] private bool selected;
    partial void OnSelectedChanged(bool value) => changed();

    internal AssociationRow(ImageAssociations.Entry entry, ImageAssociations source, Action changed)
    {
        this.changed = changed;
        Extension = entry.Extension;
        using var stream = new MemoryStream(FormatIcons.Create(Extension), writable: false);
        var frames = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
        Icon = frames.Single(f => f.PixelWidth == 48);
        Icon.Freeze();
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
    private readonly Func<string, bool> showPicker;
    internal AssociationsViewModel(ImageAssociations source, Action<string>? launch = null, Func<string, bool>? showPicker = null)
    {
        this.source = source;
        this.showPicker = showPicker ?? DefaultAppPicker.TryShow;
        this.launch = launch ?? (uri => Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }));
    }

    [ObservableProperty] private AssociationRow[] rows = [];
    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool busy;
    private bool registered;
    public bool Ready => !Busy && Rows.Length > 0;
    public bool Pending => Rows.Any(r => r.Selected != r.Registered);
    public bool CanRepair => Ready && !Pending;
    public bool CanOpen => Ready && !Pending && registered && Rows.Any(r => r.Registered);
    public string? NextExtension => Rows.FirstOrDefault(r => r.NeedsChoice)?.Extension;
    public string NextLabel => NextExtension is string ext ? Txt.Get("UI.PickExtension", ext) : "";
    public string Progress => registered ? Txt.Get("UI.AssociationProgress",
        Rows.Count(r => r.Registered && r.IsDefault), Rows.Count(r => r.Registered)) : "";

    private void NotifyState()
    {
        OnPropertyChanged(nameof(Ready));
        OnPropertyChanged(nameof(Pending));
        OnPropertyChanged(nameof(CanOpen));
        OnPropertyChanged(nameof(CanRepair));
        OnPropertyChanged(nameof(NextExtension));
        OnPropertyChanged(nameof(NextLabel));
        OnPropertyChanged(nameof(Progress));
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
        var rows = await Task.Run(() => source.List()
            .OrderBy(e => FormatIcons.Group(e.Extension))
            .Select(entry => new AssociationRow(entry, source, SelectionChanged)).ToArray());
        registered = source.RegisteredForUser;
        foreach (var group in rows.GroupBy(r => FormatIcons.Group(r.Extension)))
            group.First().Header = new AssociationGroup(group.Key, group.ToArray());
        Rows = rows;
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync(false);

    [RelayCommand]
    private Task SaveAsync() => WriteAsync(false);

    [RelayCommand]
    private Task RepairAsync() => CanRepair ? WriteAsync(true) : Task.CompletedTask;

    private async Task WriteAsync(bool repair)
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
            if (repair)
            {
                int count = await Task.Run(() => source.Repair(exe));
                if (count > 0) ImageAssociations.SHChangeNotify(0x08000000, 0, 0, 0);
                await ReadAsync();
                Status = count > 0 ? Txt.Get("UI.RepairedFormats", count) : Txt.Get("UI.NoFormatsToRepair");
                return;
            }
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

    /// <summary>Jedno kliknięcie otwiera jeden wybór. Po anulowaniu nie przechodzimy samoczynnie dalej.</summary>
    [RelayCommand]
    private async Task ChooseAsync(string? extension)
    {
        if (!CanOpen || extension == null || !Rows.Any(r => r.Extension == extension && r.NeedsChoice)) return;
        if (!showPicker(extension))
        {
            Status = Txt.Get("UI.PickerFallback", extension);
            OpenDefaults();
            return;
        }
        await LoadAsync();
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
