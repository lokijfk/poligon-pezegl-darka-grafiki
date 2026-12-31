using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class EditWindowViewModel
{
    private readonly RotationSource? jpeg;
    public string RotationHint => Loaded && !Pending && history[index].Turns is > 0
        ? Txt.Get("UI.EdLossless") : "";

    [ObservableProperty] private int saturation;
    [ObservableProperty] private int red;
    [ObservableProperty] private int green;
    [ObservableProperty] private int blue;
    [ObservableProperty] private int filterPower = 80;
    [ObservableProperty] private bool available = true;
    [ObservableProperty] private BitmapSource? histogram;
    [ObservableProperty] private string hex = "#FFFFFF";
    [ObservableProperty] private string rgb = "RGB(255, 255, 255)";
    [ObservableProperty] private Brush sampleBrush = Brushes.White;
    [ObservableProperty] private int cropMode;
    [ObservableProperty] private string ratioX = "3";
    [ObservableProperty] private string ratioY = "2";
    [ObservableProperty] private string markText = "";
    [ObservableProperty] private string markColor = "#FFFFFF";
    [ObservableProperty] private int markOpacity = 65;

    partial void OnSaturationChanged(int value) => PreviewTone();
    partial void OnRedChanged(int value) => PreviewTone();
    partial void OnGreenChanged(int value) => PreviewTone();
    partial void OnBlueChanged(int value) => PreviewTone();
    partial void OnImageChanged(BitmapSource? value) => Histogram = value == null ? null : EditorTools.Histogram(value);

    private BitmapSource AdjustColors(BitmapSource source) =>
        ImageEdits.Adjust(source, Brightness, Contrast, Saturation, Red, Green, Blue);

    /// <summary>Pobiera dokładny piksel oryginalnej rozdzielczości wraz z bieżącą korekcją.</summary>
    internal void Sample(Point point, Size size)
    {
        if (!Loaded || size.Width <= 0 || size.Height <= 0) return;
        int x = Math.Clamp((int)(point.X / size.Width * SourceWidth), 0, SourceWidth - 1);
        int y = Math.Clamp((int)(point.Y / size.Height * SourceHeight), 0, SourceHeight - 1);
        var pixel = new byte[4];
        EditorTools.Bgra(AdjustColors(new CroppedBitmap(Current, new Int32Rect(x, y, 1, 1)))).CopyPixels(pixel, 4, 0);
        Hex = $"#{pixel[2]:X2}{pixel[1]:X2}{pixel[0]:X2}";
        Rgb = $"RGB({pixel[2]}, {pixel[1]}, {pixel[0]})";
        SampleBrush = new SolidColorBrush(Color.FromRgb(pixel[2], pixel[1], pixel[0]));
        MarkColor = Hex;
    }

    [RelayCommand]
    private void CopyColor(string format)
    {
        try { Clipboard.SetText(format == "HEX" ? Hex : Rgb); }
        catch (System.Runtime.InteropServices.ExternalException) { Status = Txt.Get("Message.CouldNotWriteToClipboard"); }
    }

    partial void OnCropModeChanged(int value) => Selection = Int32Rect.Empty;
    partial void OnRatioXChanged(string value) => Selection = Int32Rect.Empty;
    partial void OnRatioYChanged(string value) => Selection = Int32Rect.Empty;

    /// <summary>Utrzymuje punkt rozpoczęcia przeciągania także przy kadrowaniu od prawej lub od dołu.</summary>
    private Int32Rect Constrain(Int32Rect area, Point start, Point end)
    {
        if (CropMode <= 0 || (area.Width == 0 && area.Height == 0)) return area;
        (int x, int y) = CropMode switch { 1 => (1, 1), 2 => (4, 3), 3 => (16, 9), _ => (0, 0) };
        if (x == 0 && (!int.TryParse(RatioX, out x) || !int.TryParse(RatioY, out y) || x <= 0 || y <= 0))
        {
            Status = Txt.Get("UI.EdBadRatio");
            return Int32Rect.Empty;
        }
        int a = x, b = y;
        while (b != 0) (a, b) = (b, a % b);
        x /= a;
        y /= a;
        // Dłuższy ruch wyznacza rozmiar, a granice obrazu ograniczają obie osie.
        int sx = end.X < start.X ? area.X + area.Width : area.X;
        int sy = end.Y < start.Y ? area.Y + area.Height : area.Y;
        bool left = area.Width == 0 ? sx > SourceWidth / 2 : end.X < start.X;
        bool up = area.Height == 0 ? sy > SourceHeight / 2 : end.Y < start.Y;
        int limit = Math.Min((left ? sx : SourceWidth - sx) / x, (up ? sy : SourceHeight - sy) / y);
        double requested = Math.Max((double)area.Width / x, (double)area.Height / y);
        int scale = Math.Min(limit, (int)Math.Round(requested, MidpointRounding.AwayFromZero));
        if (scale == 0) return Int32Rect.Empty;
        int w = scale * x, h = scale * y;
        return new(left ? sx - w : sx, up ? sy - h : sy, w, h);
    }

    [RelayCommand]
    private async Task FilterAsync(string kind)
    {
        if (!Loaded || !Available || kind is not ("EdBlur" or "EdSharpen" or "EdNoise")) return;
        try
        {
            CommitTone();
            var source = Current;
            int amount = FilterPower;
            Available = false;
            Status = Txt.Get("UI." + kind) + "…";
            var result = await Task.Run(() => EditorTools.Filter(source, kind, amount));
            Commit(result, Txt.Get("UI." + kind));
        }
        catch (Exception ex) { Status = ex.Message; }
        finally { Available = true; }
    }

    [RelayCommand]
    private void AddMark(string kind)
    {
        if (!Loaded) return;
        var area = Selection;
        bool shape = kind is "EdFrame" or "EdEllipse";
        if (!CanCrop)
        {
            if (shape) { Status = Txt.Get("Message.DragOnThePhotoToSelect"); return; }
            int w = Math.Max(1, SourceWidth / 3), h = Math.Max(1, SourceHeight / 6);
            area = new(SourceWidth - w - SourceWidth / 30, SourceHeight - h - SourceHeight / 30, w, h);
        }
        BitmapSource? logo = null;
        Color color = Colors.White;
        try
        {
            if (kind == "EdLogo")
            {
                var dialog = new OpenFileDialog { Filter = "PNG, JPEG|*.png;*.jpg;*.jpeg", Title = Txt.Get("UI.EdLogo") };
                if (dialog.ShowDialog() != true) return;
                using var input = File.OpenRead(dialog.FileName);
                logo = ImageReader.Read(input, dialog.FileName, out _);
            }
            else
            {
                if (!shape && string.IsNullOrWhiteSpace(MarkText)) { Status = Txt.Get("UI.EdEnterText"); return; }
                if (MarkColor.Length != 7 || MarkColor[0] != '#' || !MarkColor.Skip(1).All(Uri.IsHexDigit))
                { Status = Txt.Get("UI.EdInvalidColor"); return; }
                color = (Color)ColorConverter.ConvertFromString(MarkColor);
            }
            Edit(Txt.Get("UI." + kind), source => EditorTools.Overlay(source, area, kind,
                MarkText.Trim(), color, MarkOpacity, logo));
        }
        catch (Exception ex) { Status = ex.Message; }
    }
}
