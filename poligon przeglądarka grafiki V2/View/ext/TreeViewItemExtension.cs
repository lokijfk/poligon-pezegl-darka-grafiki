
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;


namespace poligon_pezeglądarka_grafiki.View.ext;

/// <summary>Wyszukuje edytor nazwy w szablonie kontrolki.</summary>
public static class TreeViewItemExtension
{
    /// <summary>Sprawdza element i jego potomków, zwracając pierwsze pole tekstowe lub <see langword="null"/>.</summary>
    public static TextBox? FindTextBox(this DependencyObject? item)
    {
        if (item == null) return null;
        if (item is TextBox textBox) return textBox;

        int count = VisualTreeHelper.GetChildrenCount(item);
        for (int i = 0; i < count; i++)
        {
            var match = VisualTreeHelper.GetChild(item, i).FindTextBox();
            if (match != null) return match;
        }
        return null;
    }
}
