using System.Windows;

namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Zamienia wartość logiczną na widoczność kontrolki.</summary>
public sealed class BooleanToVisibilityConverter : BooleanConverter<Visibility>
{
    /// <summary>Dla fałszu ukrywa kontrolkę i zwalnia zajmowane miejsce.</summary>
    public BooleanToVisibilityConverter() :
        base(Visibility.Visible, Visibility.Collapsed)
    { }
}
