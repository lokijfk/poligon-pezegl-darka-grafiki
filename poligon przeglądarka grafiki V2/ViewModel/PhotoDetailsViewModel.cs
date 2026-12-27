using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Właściwości zdjęcia bez przechowywania kopii bitmapy.</summary>
internal sealed partial class PhotoDetailsViewModel : ObservableObject
{
    internal sealed record Details(string File, string Status, string Fields, string? Map, PngAiData? Ai = null);
    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusText), nameof(FileText))]
    private Details? info;
    public string StatusText => Info?.Status ?? Txt.Get("UI.Properties");
    public string FileText => Info?.File ?? Txt.Get("UI.ChoosePhoto");
    private int revision;

    /// <summary>Pomija przelotne zaznaczenia i odrzuca spóźnione odpowiedzi.</summary>
    internal async Task SelectAsync(string? path)
    {
        int request = ++revision;
        Info = string.IsNullOrEmpty(path) ? null : new(Path.GetFileName(path), Txt.Get("Message.Reading"), "", null);
        OpenMapCommand.NotifyCanExecuteChanged();
        if (string.IsNullOrEmpty(path)) return;
        await Task.Delay(100);
        if (request != revision) return;
        Details result;
        try { result = await Task.Run(() => Read(path)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or
            InvalidOperationException or FormatException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            result = new(Path.GetFileName(path), Txt.Get("Message.CannotReadPhoto"), ex.Message, null);
        }
        if (request != revision) return;
        Info = result;
        OpenMapCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Czyta nagłówek i parametry ekspozycji bez dekodowania pełnej bitmapy.</summary>
    internal static Details Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var exif = ExifBlock.Preview(stream, out bool invalid);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var frame = decoder.Frames[0];
        string size = stream.Length >= 1048576 ? $"{stream.Length / 1048576d:N2} MiB" : $"{stream.Length / 1024d:N1} KiB";
        string format = decoder.CodecInfo?.MimeTypes?.Split(',')[0].Split('/').Last().ToUpperInvariant()
            ?? Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        string file = $"{Path.GetFileName(path)}   ·   {format}   ·   {frame.PixelWidth} × {frame.PixelHeight} px   ·   {size}";
        var ai = decoder is PngBitmapDecoder ? PngAiData.Read(stream) : null;
        if (exif == null)
        {
            string status = invalid ? Txt.Get("Message.DamagedExif") : decoder is PngBitmapDecoder or JpegBitmapDecoder || format == "WEBP"
                ? Txt.Get("Message.NoExif") : Txt.Get("Message.ExifUnsupported");
            return new(file, status, "", null, ai);
        }
        List<string> fields = [];
        string? map = null;
        try { map = exif.Describe(fields); }
        catch (Exception ex) when (ex is InvalidDataException or OverflowException) { invalid = true; }
        return new(file, invalid ? Txt.Get("Message.IncompleteExif") : "EXIF", string.Join("   ·   ", fields), map, ai);
    }

    /// <summary>Kopiuje pełną treść wybranego pola, także przy skróconym podglądzie.</summary>
    [RelayCommand]
    private void CopyAi(AiItem? item)
    {
        if (item == null) return;
        try { System.Windows.Clipboard.SetText(item.Text); }
        catch (System.Runtime.InteropServices.COMException ex)
        {
            new Services.DialogService().Show(new(Txt.Get("Message.CouldNotCopyAiData"), ex.Message, error: true));
        }
    }

    private bool HasMap => Info?.Map != null;

    /// <summary>Wysyła współrzędne do przeglądarki wyłącznie na żądanie użytkownika.</summary>
    [RelayCommand(CanExecute = nameof(HasMap))]
    private void OpenMap()
    {
        if (Info?.Map is not string url) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            new Services.DialogService().Show(new(Txt.Get("Message.CouldNotOpenMap"), ex.Message, error: true));
        }
    }
}
