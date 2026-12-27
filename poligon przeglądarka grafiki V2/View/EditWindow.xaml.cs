using poligon_pezeglądarka_grafiki.ViewModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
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

    /// <summary>Rozpoczyna zaznaczanie również w kierunku od prawej do lewej.</summary>
    private void StartCrop(object sender, MouseButtonEventArgs e)
    {
        start = e.GetPosition(CropLayer);
        CropLayer.CaptureMouse();
        MoveCrop(sender, e);
    }

    /// <summary>Przekazuje aktualne granice do modelu.</summary>
    private void MoveCrop(object sender, MouseEventArgs e)
    {
        if (CropLayer.IsMouseCaptured && DataContext is EditWindowViewModel model)
            model.Select(start, e.GetPosition(CropLayer), CropLayer.RenderSize);
    }

    /// <summary>Kończy zaznaczanie także poza zdjęciem.</summary>
    private void EndCrop(object sender, MouseButtonEventArgs e)
    {
        MoveCrop(sender, e);
        CropLayer.ReleaseMouseCapture();
    }

    /// <summary>Dopasowuje obrys do pełnych pikseli oryginału.</summary>
    private void UpdateCrop(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(EditWindowViewModel.Selection) or nameof(EditWindowViewModel.Image))
            || sender is not EditWindowViewModel model) return;
        var rect = model.Selection;
        CropBox.Visibility = rect.Width > 0 && rect.Height > 0 ? Visibility.Visible : Visibility.Hidden;
        if (CropBox.Visibility != Visibility.Visible || model.Image == null) return;
        double x = (double)model.Image.PixelWidth / model.SourceWidth;
        double y = (double)model.Image.PixelHeight / model.SourceHeight;
        Canvas.SetLeft(CropBox, rect.X * x);
        Canvas.SetTop(CropBox, rect.Y * y);
        CropBox.Width = rect.Width * x;
        CropBox.Height = rect.Height * y;
        CropBox.StrokeThickness = model.Image.PixelWidth / 600.0;
    }

    /// <summary>Chroni niezapisane zmiany również po anulowaniu zapisu.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || DataContext is not EditWindowViewModel { Dirty: true } model) return;
        var answer = MessageBox.Show(this, "Zapisać zmiany przed zamknięciem?", "Edytor",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes) model.SaveCommand.Execute(null);
        e.Cancel = answer != MessageBoxResult.No && model.Dirty;
    }
}
