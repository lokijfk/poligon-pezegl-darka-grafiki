
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;


namespace poligon_pezeglądarka_grafiki.View.ext;

public static class TreeViewItemExtension
{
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
