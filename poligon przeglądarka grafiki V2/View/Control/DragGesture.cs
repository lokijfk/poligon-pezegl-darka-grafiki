using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Łączy pojedyncze naciśnięcie z ruchem myszy w tej samej kontrolce.</summary>
internal sealed class DragGesture<T> where T : class
{
    private T? source;
    private Point origin;

    internal void Press(Point point, T? item)
    {
        origin = point;
        source = item;
    }

    internal void Cancel() => source = null;

    /// <summary>Po przekroczeniu progu Windows można rozpocząć przeciąganie tylko raz.</summary>
    internal T? Move(Point point, bool pressed)
    {
        if (!pressed) Cancel();
        if (source == null || (Math.Abs(point.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(point.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance)) return null;
        var item = source;
        Cancel();
        return item;
    }

    /// <summary>Pomija rozwijanie gałęzi, przyciski, edycję nazwy i suwaki.</summary>
    internal static bool IsContent(object source)
    {
        for (var node = source as Visual; node != null; node = VisualTreeHelper.GetParent(node) as Visual)
        {
            if (node is ButtonBase or TextBoxBase or ScrollBar or Thumb) return false;
            if (node is TreeViewItem or ListBoxItem) return true;
        }
        return false;
    }

    internal static void Attach(FrameworkElement view, Func<Point, T?> hitTest, Action<T> start)
    {
        var gesture = new DragGesture<T>();
        // Zaznaczenie grupowe może już oznaczyć naciśnięcie jako obsłużone.
        view.AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            gesture.Cancel();
            if (e.ChangedButton != MouseButton.Left || e.ClickCount != 1 ||
                view.ContextMenu?.IsOpen == true || !IsContent(e.OriginalSource)) return;
            Point point = e.GetPosition(view);
            gesture.Press(point, hitTest(point));
        }), true);
        view.AddHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler((_, _) => gesture.Cancel()), true);
        view.ContextMenuOpening += (_, _) => gesture.Cancel();
        view.ContextMenuClosing += (_, _) => gesture.Cancel();
        view.LostMouseCapture += (_, _) => gesture.Cancel();
        view.MouseLeave += (_, _) => gesture.Cancel();
        view.Unloaded += (_, _) => gesture.Cancel();
        view.PreviewMouseMove += (_, e) =>
        {
            if (gesture.Move(e.GetPosition(view), e.LeftButton == MouseButtonState.Pressed &&
                e.RightButton == MouseButtonState.Released && view.ContextMenu?.IsOpen != true) is T item)
                start(item);
        };
    }
}
