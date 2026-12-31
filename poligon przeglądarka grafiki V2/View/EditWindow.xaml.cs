using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using MaterialDesignThemes.Wpf;
using System.Windows.Input;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Okno edycji z zaznaczeniem w układzie współrzędnych podglądu.</summary>
public partial class EditWindow : Window
{
    /// <summary>Pierwszy narożnik zaznaczenia.</summary>
    private Point start;

    /// <summary>Łączy warstwę zaznaczenia ze zmianami obrazu.</summary>
    public EditWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is EditWindowViewModel old) old.PropertyChanged -= UpdateCrop;
            if (e.NewValue is EditWindowViewModel model) model.PropertyChanged += UpdateCrop;
        };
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

    private void MinimizeEditor(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void ToggleSize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void CloseEditor(object sender, RoutedEventArgs e) => Close();

    /// <summary>Pobiera kolor spod prawego przycisku myszy.</summary>
    private void SampleColor(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is EditWindowViewModel model)
            model.Sample(e.GetPosition(CropLayer), CropLayer.RenderSize);
        e.Handled = true;
    }

    private void StartCrop(object sender, MouseButtonEventArgs e)
    {
        start = e.GetPosition(CropLayer);
        CropLayer.CaptureMouse();
        MoveCrop(sender, e);
    }

    /// <summary>Rysuje tylko podgląd, również po wyjechaniu poza obraz.</summary>
    private void MoveCrop(object sender, MouseEventArgs e)
    {
        if (!CropLayer.IsMouseCaptured || DataContext is not EditWindowViewModel model) return;
        var end = e.GetPosition(CropLayer);
        if (model.CropMode == 0)
            CropLayer.ShowFrame(Rect.Intersect(new Rect(start, end), new Rect(CropLayer.RenderSize)));
        else
            DrawSelection(model, model.PreviewSelection(start, end, CropLayer.RenderSize));
    }

    /// <summary>Kończy zaznaczanie także poza zdjęciem.</summary>
    private void EndCrop(object sender, MouseButtonEventArgs e)
    {
        if (!CropLayer.IsMouseCaptured) return;
        try
        {
            if (DataContext is EditWindowViewModel model)
                model.Select(start, e.GetPosition(CropLayer), CropLayer.RenderSize);
        }
        finally { CropLayer.ReleaseMouseCapture(); }
    }

    private void RestoreCrop(object sender, MouseEventArgs e)
    {
        if (DataContext is EditWindowViewModel model) DrawSelection(model, model.Selection);
    }

    /// <summary>Dopasowuje obrys do pełnych pikseli oryginału.</summary>
    private void UpdateCrop(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(EditWindowViewModel.Selection) or nameof(EditWindowViewModel.Image))
            || sender is not EditWindowViewModel model) return;
        DrawSelection(model, model.Selection);
    }

    private void DrawSelection(EditWindowViewModel model, Int32Rect rect)
    {
        if (rect.IsEmpty || model.Image == null)
        {
            CropLayer.ShowFrame(Rect.Empty);
            return;
        }
        double x = (double)model.Image.PixelWidth / model.SourceWidth;
        double y = (double)model.Image.PixelHeight / model.SourceHeight;
        CropLayer.ShowFrame(new Rect(rect.X * x, rect.Y * y, rect.Width * x, rect.Height * y));
    }

    /// <summary>Chroni niezapisane zmiany również po anulowaniu zapisu.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && DataContext is EditWindowViewModel model) e.Cancel = !model.Available || !model.RequestClose();
    }
}
