using System.Globalization;
using System.Windows.Data;

namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Przygotowuje tekst nazwy dostępności kontrolki.</summary>
public class AutomationPropertiesNameConverter : IValueConverter
{
    /// <summary>Współdzielona instancja konwertera.</summary>
    public static readonly AutomationPropertiesNameConverter Instance = new();

    /// <summary>Zwraca przekazany tekst lub pusty ciąg dla wartości innego typu.</summary>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string stringValue)
        {
            return stringValue;
        }
        return string.Empty;
    }

    /// <summary>Konwersja odwrotna nie jest obsługiwana.</summary>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}