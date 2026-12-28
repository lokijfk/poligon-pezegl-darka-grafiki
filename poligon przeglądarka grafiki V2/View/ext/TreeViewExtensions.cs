
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.View.ext;

/// <summary>Udostępnia operacje trafienia kursorem w drzewie.</summary>
public static class TreeViewExtensions
{
    /// <summary>Zwraca kontener węzła pod podanym punktem lub <see langword="null"/> poza węzłem.</summary>
    public static TreeViewItem? GetItem(this TreeView treeView, System.Windows.Point position)
    {
        DependencyObject? item = VisualTreeHelper.HitTest(treeView, position)?.VisualHit;
        while (item != null && !(item is TreeViewItem))
        {
            item = VisualTreeHelper.GetParent(item);
        }
        return item as TreeViewItem;

    }

}
