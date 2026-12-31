
using System.Diagnostics;
using poligon_pezeglądarka_grafiki.View.Control;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;


namespace poligon_pezeglądarka_grafiki.View.ext;

/// <summary>Wyszukuje elementy wizualne listy.</summary>
public static class ListBoxExtensions
{
    /// <summary>Znajduje kontener elementu pod kursorem.</summary>
    public static ListBoxItem? GetListBoxItem(this ListBox listBox, System.Windows.Point position)
    {
        // tu jest problem jak jest urzywany suwak z boku to szaleje
        try
        {
            if (listBox != null)
            {
                HitTestResult resultHit = VisualTreeHelper.HitTest(listBox, position);
                if (resultHit != null)
                {
                    DependencyObject item = resultHit.VisualHit as DependencyObject;
                    if (item != null)
                    {
                        while (item != null && !(item is ListBoxItem))
                        {
                            item = VisualTreeHelper.GetParent(item);
                        }
                    }
                    return item as ListBoxItem;
                }
            }

        }
        catch (System.Exception ex)
        {
            Debug.WriteLine(ex);
        }
        return null;
    }

    #region Test ScrollViewer

    /// <summary>Wyszukuje kontrolkę przewijania listy.</summary>
    public static ScrollViewer? GetScrollViewer(this ItemsControl listBox)
    {
        return xGetVisualChild<ScrollViewer>(listBox);
    }

    /// <summary>Udostępnia panel obliczający pozycje wierszy miniatur.</summary>
    internal static GalleryPanel? GetGalleryPanel(this ListBox listBox) => xGetVisualChild<GalleryPanel>(listBox);

    /// <summary>Przeszukuje drzewo wizualne w poszukiwaniu pierwszego elementu danego typu.</summary>
    private static T? xGetVisualChild<T>(DependencyObject parent) where T : Visual
    {
        T? child = null;
        int numVisuals = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < numVisuals; i++)
        {
            var v = (Visual)VisualTreeHelper.GetChild(parent, i);
            child = v as T ?? xGetVisualChild<T>(v);
            if (child != null)
            {
                break;
            }
        }
        return child;
    }

    #endregion
}
