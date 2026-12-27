
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.View.ext;

/// <summary>Wyszukuje elementy w drzewach kontrolek WPF.</summary>
/// <remarks>Źródło metod przeszukiwania drzewa: <see href="http://www.hardcodet.net/2009/06/finding-elements-in-wpf-tree-both-ways">Hardcodet</see>.</remarks>
public static class DependencyObjectExtension
{
   /*
    public static Grid GetParentAsGrid(this DependencyObject item)
    {
        //DependencyObject item = block;
        while (item != null && !(item is Grid))
        {
            item = VisualTreeHelper.GetParent(item);
        }
        return item as Grid;
    }
   */
    /// <summary>Wyszukuje nadrzędny kontener węzła katalogu.</summary>
    public static TreeViewItem? GetTreeViewItem(this DependencyObject item)
    {
        //DependencyObject item = block;
        while (item != null && !(item is TreeViewItem))
        {
            item = VisualTreeHelper.GetParent(item);
        }
        return item as TreeViewItem;
    }

    /*
    public static T FindVisualChild<T>(DependencyObject obj) where T : DependencyObject
    {
        if (obj != null)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            {
                var child = VisualTreeHelper.GetChild(obj, i);
                if (child is T)
                {
                    return (T)child;
                }

                T childItem = FindVisualChild<T>(child);
                if (childItem != null) return childItem;
            }
        }
        return null;
    }*/

    /*
    public static TextBox GetSisTexBox(this DependencyObject item)
    {
        //DependencyObject item = block;

        var parent = VisualTreeHelper.GetParent(item);
        foreach (var child in LogicalTreeHelper.GetChildren(parent))
        {
            if (child is TextBox textBox)
            {
                return textBox;
            }
        }
        return null;
    }
    */

    /// <summary>Szuka etykiety tekstowej pod tym samym rodzicem co pole edycji.</summary>
    public static TextBlock? GetSisTextBlock(this DependencyObject item)
    {
        //DependencyObject item = block;
        /*
        var parent = VisualTreeHelper.GetParent(item);
        foreach (var child in LogicalTreeHelper.GetChildren(parent))
        {
            if (child is TextBlock textBlock)
            {
                return textBlock;
            }
        }
        return null;
        */
        var parent = VisualTreeHelper.GetParent(item);
        return FindChildren<TextBlock>(parent).FirstOrDefault();
    }
    
    /*
    public static ListBoxItem GetParentAsListBoxItem(this DependencyObject item)
    {

        return TryFindParent<ListBoxItem>(item);
    }

    public static ListBox GetParentAsListBox(this DependencyObject item)
    {

        return TryFindParent<ListBox>(item);
    }
    */
    //dodać listbox i listboxitem

    /// <summary>Wyszukuje najbliższego przodka wskazanego typu.</summary>
    /// <typeparam name="T">Szukany typ przodka.</typeparam>
    /// <param name="child">Element początkowy, pomijany przy porównywaniu typu.</param>
    /// <returns>Najbliższy pasujący przodek lub <see langword="null"/>.</returns>
    public static T? TryFindParent<T>(this DependencyObject child)
        where T : DependencyObject
    {
        //pobierz element nadrzędny
        var parentObject = GetParentObject(child);

        //dotarliśmy do końca drzewa 
        if (parentObject == null) return null;

        //sprawdza, czy obiekt nadrzędny pasuje do typu, którego szukamy 
        var parent = parentObject as T;
        if (parent != null)
        {
            return parent;
        }
        else
        {
            //użyj rekurencji, aby przejść do następnego poziomu
            return TryFindParent<T>(parentObject);
        }
    }

    /// <summary>Odczytuje rodzica elementu wizualnego lub elementu treści.</summary>
    public static DependencyObject? GetParentObject(this DependencyObject child)
    {
        if (child == null) return null;

        //obsługa elementów zawartości oddzielnie 
        var contentElement = child as ContentElement;
        if (contentElement != null)
        {
            DependencyObject parent = ContentOperations.GetParent(contentElement);
            if (parent != null) return parent;

            var fce = contentElement as FrameworkContentElement;
            return fce != null ? fce.Parent : null;
        }

        //spróbuj również wyszukać rodzica w elementach frameworka (takich jak DockPanel itp.)
        var frameworkElement = child as FrameworkElement;
        if (frameworkElement != null)
        {
            DependencyObject parent = frameworkElement.Parent;
            if (parent != null) return parent;
        }

        //jeśli to nie jest ContentElement/FrameworkElement, polegaj na VisualTreeHelper
        return VisualTreeHelper.GetParent(child);
    }

    /// <summary>Wylicza potomków pasujących do podanego typu.</summary>
    /// <typeparam name="T">Typ zwracanych potomków.</typeparam>
    /// <param name="source">Korzeń wyszukiwania. Sam nie trafia do wyniku.</param>
    public static IEnumerable<T> FindChildren<T>(this DependencyObject source) where T : DependencyObject
    {
        if (source != null)
        {
            var childs = GetChildObjects(source);
            foreach (DependencyObject child in childs)
            {
                //Analizuj, czy elementy potomne pasują do żądanego typu
                if (child == null) continue;
                if (child is T match) yield return match;

                //rekursywne drzewo 
                foreach (T descendant in FindChildren<T>(child))
                {
                    yield return descendant;
                }
            }
        }
    }


    /// <summary>Udostępnia bezpośrednie elementy potomne kontrolki.</summary>
    public static IEnumerable<DependencyObject> GetChildObjects(this DependencyObject parent)
    {
        if (parent == null) yield break;

        if (parent is ContentElement || parent is FrameworkElement)
        {
            //użyj drzewa logicznego dla elementów zawartości/frameworka
            foreach (object obj in LogicalTreeHelper.GetChildren(parent))
            {
                var depObj = obj as DependencyObject;
                if (depObj != null) yield return (DependencyObject)obj;
            }
        }
        else
        {
            //domyślnie użyj drzewa wizualnego
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                yield return VisualTreeHelper.GetChild(parent, i);
            }
        }
    }

    /// <summary>Wyszukuje kontrolkę wskazanego typu w miejscu trafienia kursora.</summary>
    /// <typeparam name="T">Typ szukanego elementu.</typeparam>
    /// <param name="reference">Kontrolka wyznaczająca układ współrzędnych.</param>
    /// <param name="point">Położenie kursora względem tej kontrolki.</param>
    /// <returns>Trafiony element, jego pasujący przodek lub <see langword="null"/>.</returns>
    public static T? TryFindFromPoint<T>(UIElement reference, Point point)
        where T : DependencyObject
    {
        var element = reference.InputHitTest(point) as DependencyObject;

        if (element == null) return null;
        else if (element is T) return (T)element;
        else return TryFindParent<T>(element);
    }
}
