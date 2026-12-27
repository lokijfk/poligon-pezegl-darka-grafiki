
using System.Windows.Controls;
using System.Windows.Data;


namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Udostępnia zaznaczenie listy jako parametr polecenia.</summary>
internal class ListConverter : IValueConverter
{

    /// <summary>Zwraca zaznaczone elementy lub <see langword="null"/>, gdy nie ma zaznaczenia.</summary>
    public object? Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        if (value is ListBox list)
        {
            if (list.SelectedItem == null || list.SelectedItems.Count == 0)
            {
                return null;
            }
            else
            {
                return list.SelectedItems;
            }
        }
        //if(value is System.Windows.Controls.SelectedItemCollection)
        return null;
    }
    /// <summary>Konwersja odwrotna nie jest obsługiwana.</summary>
    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
