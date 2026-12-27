using System.Globalization;
using System.Windows.Data;

namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Przypisuje wartości logiczne do dwóch wartości typu docelowego.</summary>
public class BooleanConverter<T>(T trueValue, T falseValue) : IValueConverter
{
    /// <summary>Wynik dla prawdy.</summary>
    public T TrueValue { get; set; } = trueValue;
    /// <summary>Wynik dla fałszu lub wartości innego typu.</summary>
    public T FalseValue { get; set; } = falseValue;

    /// <summary>Wybiera wynik na podstawie wartości logicznej.</summary>
    public virtual object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool boolValue && boolValue ? TrueValue : FalseValue;

    /// <summary>Porównuje wartość z wynikiem przypisanym do prawdy.</summary>
    public virtual object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is T tValue && EqualityComparer<T>.Default.Equals(tValue, TrueValue);
}
