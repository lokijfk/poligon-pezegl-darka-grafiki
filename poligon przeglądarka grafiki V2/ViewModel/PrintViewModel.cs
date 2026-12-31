using CommunityToolkit.Mvvm.ComponentModel;
using poligon_pezeglądarka_grafiki.Services;
using System.Windows;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Parametry zachowane między wydrukami w tym samym oknie.</summary>
internal sealed class PrintOptions
{
    internal int Format;
    internal bool Landscape;
    internal double Margin = 10;
    internal double Scale = 100;
}

internal sealed class PrintViewModel : ObservableObject
{
    private static readonly Size[] sizes = [new(210,297), new(297,420), new(148,210), new(215.9,279.4), new(100,150)];
    public string[] Formats { get; } = ["A4", "A3", "A5", "Letter", "10 × 15 cm"];
    private readonly PrintOptions options;
    private readonly BitmapSource full;
    private readonly BitmapSource? fragment;
    private bool selected;

    internal PrintViewModel(BitmapSource image, Int32Rect selection, PrintOptions options)
    {
        this.options = options;
        full = image;
        if (!full.IsFrozen) full.Freeze();
        if (selection.Width > 0 && selection.Height > 0)
        {
            fragment = new CroppedBitmap(full, selection);
            fragment.Freeze();
            selected = true;
        }
    }

    private void Update()
    {
        OnPropertyChanged(nameof(Layout));
        OnPropertyChanged(nameof(Info));
    }

    public bool HasSelection => fragment != null;
    public bool SelectedOnly { get => selected; set { if (SetProperty(ref selected, value && HasSelection)) Update(); } }
    public int Format { get => options.Format; set { if ((uint)value < sizes.Length && SetProperty(ref options.Format, value)) Update(); } }
    public bool Landscape { get => options.Landscape; set { if (SetProperty(ref options.Landscape, value)) Update(); } }
    public double Margin { get => options.Margin; set { if (SetProperty(ref options.Margin, value)) Update(); } }
    public double Scale { get => options.Scale; set { if (SetProperty(ref options.Scale, value)) Update(); } }
    internal Size Media => sizes[Format];
    public PhotoPrint Layout => PhotoPrint.Fit(selected ? fragment! : full,
        Landscape ? new Size(Media.Height, Media.Width) : Media, Margin, Scale);
    public string Info
    {
        get
        {
            var page = Layout;
            return $"{page.Image.PixelWidth} × {page.Image.PixelHeight} px\n{page.Bounds.Width:0.#} × {page.Bounds.Height:0.#} mm  ·  {25.4 * page.Image.PixelWidth / page.Bounds.Width:0} dpi";
        }
    }
}
