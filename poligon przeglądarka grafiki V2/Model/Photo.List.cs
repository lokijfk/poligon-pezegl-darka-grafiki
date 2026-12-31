using System.IO;
using ImageMagick;

namespace poligon_pezeglądarka_grafiki.Model;

public partial class Photo
{
    private static readonly SemaphoreSlim readers = new(3);
    private string? dimensions, taken;

    /// <summary>Odczyt nagłówka zaczyna się dopiero po pokazaniu odpowiedniej komórki.</summary>
    public string Dimensions => Cell(ref dimensions, false);
    public string Taken => Cell(ref taken, true);

    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(Stars))]
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private int rating;
    public string Stars => new('★', Math.Clamp(Rating, 0, 5));

    private string Cell(ref string? value, bool date)
    {
        if (value != null) return value;
        value = "…";
        _ = FillAsync(Path, date, Ctoken);
        return value;
    }

    private async Task FillAsync(string file, bool date, CancellationToken token)
    {
        try
        {
            await readers.WaitAsync(token);
            string text;
            try
            {
                text = await Task.Run(() => date
                    ? ReadDate(file)?.ToString("yyyy-MM-dd HH:mm:ss") ?? "—"
                    : ReadSize(file).Text, token);
            }
            finally { readers.Release(); }
            if (token.IsCancellationRequested || Path != file) return;
            if (date) taken = text; else dimensions = text;
            OnPropertyChanged(date ? nameof(Taken) : nameof(Dimensions));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    internal static DateTime? ReadDate(string file)
    {
        try
        {
            string? value = ExifBlock.Read(file)?.Metadata().Taken;
            if (DateTime.TryParseExact(value, "yyyy:MM:dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var date)) return date;
        }
        catch (Exception) { /* Brak dostępu lub uszkodzony EXIF. */ }
        return null;
    }

    internal static (long Pixels, string Text) ReadSize(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            var info = new MagickImageInfo(stream);
            return ((long)info.Width * info.Height, $"{info.Width} × {info.Height}");
        }
        catch (Exception) { return (0, "—"); }
    }
}
