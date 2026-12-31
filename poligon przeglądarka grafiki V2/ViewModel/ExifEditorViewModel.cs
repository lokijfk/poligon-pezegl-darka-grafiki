using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Formularz EXIF. Zmiany pozostają lokalne aż do zatwierdzenia zapisu.</summary>
internal sealed partial class ExifEditorViewModel : ObservableObject
{
    private readonly ExifDocument document;
    private readonly IDialogService dialogs = new DialogService();
    private readonly string initialLat, initialLon;
    internal event Action? Completed;
    internal bool Replaced { get; private set; }
    public string Name => Path.GetFileName(document.Path);
    public bool Editable => document.Editable;
    [ObservableProperty] private string author;
    [ObservableProperty] private string description;
    [ObservableProperty] private string rights;
    [ObservableProperty] private string taken;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Location))] private string latitude;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Location))] private string longitude;
    [ObservableProperty] private string error = "";
    [ObservableProperty] private bool available = true;
    public GeoPoint? Location => GeoPoint.Parse(Latitude, Longitude);

    internal ExifEditorViewModel(ExifDocument source)
    {
        document = source;
        var fields = source.Fields;
        author = fields.Author;
        description = fields.Description;
        rights = fields.Rights;
        taken = DateTime.TryParseExact(fields.Taken, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : fields.Taken;
        initialLat = latitude = fields.Location?.Lat.ToString("0.#######", CultureInfo.InvariantCulture) ?? "";
        initialLon = longitude = fields.Location?.Lon.ToString("0.#######", CultureInfo.InvariantCulture) ?? "";
    }

    partial void OnLatitudeChanged(string value) => BrowserCommand.NotifyCanExecuteChanged();
    partial void OnLongitudeChanged(string value) => BrowserCommand.NotifyCanExecuteChanged();

    internal void Pick(GeoPoint point)
    {
        if (!Editable) return;
        Latitude = point.Lat.ToString("F6", CultureInfo.InvariantCulture);
        Longitude = point.Lon.ToString("F6", CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private void ClearGps() => Latitude = Longitude = "";

    private bool HasLocation => Location != null;

    [RelayCommand(CanExecute = nameof(HasLocation))]
    private void Browser()
    {
        if (Location is not { } point) return;
        try { Process.Start(new ProcessStartInfo(point.Url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        { Error = Txt.Get("Message.CouldNotOpenMap"); }
    }

    internal ExifFields Validate()
    {
        var location = Latitude == initialLat && Longitude == initialLon ? document.Fields.Location : Location;
        if (location == null && (Latitude.Trim().Length != 0 || Longitude.Trim().Length != 0))
            throw new InvalidDataException(Txt.Get("UI.ExBadGps"));
        string date = Taken.Trim();
        if (date != document.Fields.Taken && date.Length != 0)
        {
            if (!DateTime.TryParseExact(date, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed)) throw new InvalidDataException(Txt.Get("UI.ExBadDate"));
            date = parsed.ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
        return new(Author, Description, Rights, date, location);
    }

    [RelayCommand]
    private async Task SaveAsync(string mode)
    {
        if (!Editable || !Available) return;
        Error = "";
        try
        {
            var fields = Validate();
            if (fields == document.Fields) { Error = Txt.Get("UI.ExUnchanged"); return; }
            bool replace = mode == "replace";
            string target = document.Path;
            if (replace)
            {
                if (dialogs.Show(new(Txt.Get("UI.ExEdit"), Txt.Get("UI.ExConfirm", Name),
                    Txt.Get("Message.Replace"), destructive: true)) != DialogChoice.Accept) return;
            }
            else
            {
                var ext = Path.GetExtension(target);
                var dialog = new SaveFileDialog
                {
                    InitialDirectory = Path.GetDirectoryName(target),
                    FileName = Path.GetFileNameWithoutExtension(target) + "-EXIF" + ext,
                    Filter = $"*{ext}|*{ext}", DefaultExt = ext, OverwritePrompt = false
                };
                if (dialog.ShowDialog() != true) return;
                target = dialog.FileName;
                if (File.Exists(target) || !Path.GetExtension(target).Equals(ext, StringComparison.OrdinalIgnoreCase))
                    throw new IOException(Txt.Get("UI.ExNewName"));
            }
            Available = false;
            await Task.Run(() => document.Save(target, fields));
            Replaced = replace;
            Completed?.Invoke();
        }
        catch (Exception ex) { Error = ex.Message; }
        finally { Available = true; }
    }
}
