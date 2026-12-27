
using System.Globalization;
using System.Windows.Data;

namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Buduje etykietę katalogu na podstawie kilku powiązań.</summary>
[ValueConversion(typeof(string[]), typeof(string))]
public class MulitConverterStringToString : IMultiValueConverter
{
    /// <summary>Dołącza licznik do nazwy, jeśli ustawienia zezwalają na jego wyświetlenie.</summary>
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        string name;
        if ((values.Length == 3) && (bool.TryParse(values[2]?.ToString(), out bool visible) && visible))
        {
            //Debug.WriteLine("3: " + values[2].ToString());
            if (values[1] != null && values[1].ToString() != "")
            {
                name = $"{values[0]} [{values[1]}]";
            }
            else
            {
                name = $"{values[0]} [0]";
            }
        }
        else
        {
            name = $"{values[0]}";
        }
        return name;
    }

    /// <summary>Konwersja odwrotna nie jest obsługiwana.</summary>
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
