using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.View;

public partial class PrintWindow : Window
{
    private readonly PrintViewModel model;
    private readonly string path;

    internal PrintWindow(string path, PrintViewModel model)
    {
        InitializeComponent();
        this.path = path;
        DataContext = this.model = model;
    }

    internal static void ShowPreview(Window owner, string path, Func<BitmapSource> source, Int32Rect selection, PrintOptions options)
    {
        try
        {
            new PrintWindow(path, new(source(), selection, options)) { Owner = owner }.ShowDialog();
        }
        catch (Exception ex)
        {
            new DialogService().Show(new(Txt.Get("UI.PrintTitle"), ex.Message, error: true));
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ((HwndSource)PresentationSource.FromVisual(this)).AddHook(MainWindow.HookProc);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (SizeIcon != null) SizeIcon.Kind = WindowState == WindowState.Maximized
            ? PackIconKind.WindowRestore : PackIconKind.WindowMaximize;
    }

    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void ToggleSize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Exit(object sender, RoutedEventArgs e) => Close();
    private void CheckClosing(object sender, CancelEventArgs e) => e.Cancel = !IsEnabled;

    private async void SavePdf(object sender, RoutedEventArgs e)
    {
        try
        {
            Error.Text = "";
            var dialog = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", DefaultExt = ".pdf",
                FileName = Path.GetFileNameWithoutExtension(path) + ".pdf", OverwritePrompt = true };
            if (dialog.ShowDialog(this) != true) return;
            var page = model.Layout;
            string target = dialog.FileName;
            bool overwrite = File.Exists(target);
            IsEnabled = false;
            Progress.Visibility = Visibility.Visible;
            await Task.Run(() => page.SavePdf(target, overwrite));
            IsEnabled = true;
            Close();
        }
        catch (Exception ex)
        {
            IsEnabled = true;
            Progress.Visibility = Visibility.Collapsed;
            Error.Text = ex.Message;
        }
    }

    /// <summary>Sprawdza rzeczywisty obszar wydruku sterownika przed wysłaniem strony.</summary>
    private void Print(object sender, RoutedEventArgs e)
    {
        try
        {
            Error.Text = "";
            const double unit = 96 / 25.4;
            var page = model.Layout;
            var dialog = new PrintDialog();
            dialog.PrintTicket.PageOrientation = model.Landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
            dialog.PrintTicket.PageMediaSize = model.Format switch
            {
                0 => new(PageMediaSizeName.ISOA4),
                1 => new(PageMediaSizeName.ISOA3),
                2 => new(PageMediaSizeName.ISOA5),
                3 => new(PageMediaSizeName.NorthAmericaLetter),
                _ => new(model.Media.Width * unit, model.Media.Height * unit)
            };
            if (dialog.ShowDialog() != true) return;
            var bounds = page.Bounds;
            bounds.Scale(unit, unit);
            var area = dialog.PrintQueue.GetPrintCapabilities(dialog.PrintTicket).PageImageableArea;
            if (Math.Abs(dialog.PrintableAreaWidth - page.Paper.Width * unit) > 4 ||
                Math.Abs(dialog.PrintableAreaHeight - page.Paper.Height * unit) > 4 ||
                (area != null && !new Rect(area.OriginWidth, area.OriginHeight, area.ExtentWidth, area.ExtentHeight).Contains(bounds)))
            {
                Error.Text = Txt.Get("UI.PrintArea");
                return;
            }
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) dc.DrawImage(page.Image, bounds);
            dialog.PrintVisual(visual, Path.GetFileName(path));
            Close();
        }
        catch (Exception ex) { Error.Text = ex.Message; }
    }
}
