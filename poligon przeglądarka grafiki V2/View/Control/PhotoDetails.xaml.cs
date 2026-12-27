using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows;
using System.Windows.Controls;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Wspólny panel właściwości dla galerii i pełnego ekranu.</summary>
public partial class PhotoDetails : UserControl
{
    internal PhotoDetailsViewModel Model { get; } = new();

    /// <summary>Ścieżka powiązana z zaznaczeniem w widoku nadrzędnym.</summary>
    public static readonly DependencyProperty PhotoPathProperty = DependencyProperty.Register(
        nameof(PhotoPath), typeof(string), typeof(PhotoDetails),
        new PropertyMetadata(null, (obj, _) => ((PhotoDetails)obj).Refresh()));

    /// <summary>Plik, którego dane mają zostać wyświetlone.</summary>
    public string? PhotoPath
    {
        get => (string?)GetValue(PhotoPathProperty);
        set => SetValue(PhotoPathProperty, value);
    }

    /// <summary>Wstrzymuje odczyt po ukryciu panelu.</summary>
    public PhotoDetails()
    {
        InitializeComponent();
        ContentPanel.DataContext = Model;
        IsVisibleChanged += (_, _) => Refresh();
    }

    private void Refresh() => _ = Model.SelectAsync(IsVisible ? PhotoPath : null);
}
