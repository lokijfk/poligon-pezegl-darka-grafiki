
using System.Globalization;
using System.Windows.Data;

namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Zapewnia szerokość zastępczą na początku pomiaru kontrolki.</summary>
class WidthConverter : IValueConverter
{
    /// <summary>Zastępuje zerową szerokość wartością 200.</summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double v = (double)value;
        if (v == 0 || value == null)
        {
            return 200;
        }
        else
        {
            return v;
        }
    }

    /// <summary>Konwersja odwrotna nie jest obsługiwana.</summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
