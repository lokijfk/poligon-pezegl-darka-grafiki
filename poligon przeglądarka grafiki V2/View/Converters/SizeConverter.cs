using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Formatuje rozmiary plików dla widoku.</summary>
internal class SizeConverter : IValueConverter
{
    /// <summary>Odczytuje rozmiar w bajtach lub zwraca pusty tekst.</summary>
    object IValueConverter.Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        
        if (value is string stringValue)
        {
            if(long.TryParse(stringValue, out long size))
            {
                return Format(size);
            }
        }else if (value is long longValue)
        {
            return Format(longValue);
        }
        
        return string.Empty;
    }


    /// <summary>Dobiera jednostkę rozmiaru i formatuje wynik z dwoma miejscami po przecinku.</summary>
    internal static string Format(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double size = bytes;
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB", "PiB", "EiB"];
        int unit = 0;
        while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
        return $"{size:F2} {units[unit]}";
    }


    /// <summary>Konwersja odwrotna nie jest obsługiwana.</summary>
    object IValueConverter.ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
