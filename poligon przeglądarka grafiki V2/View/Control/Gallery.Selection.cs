using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.View.ext;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace poligon_pezeglądarka_grafiki.View.Control;

public partial class Gallery
{
    private SelectionFrame? marquee;
    private Point anchor;
    private HashSet<Photo> initial = [];
    private readonly DispatcherTimer edgeScroll = new() { Interval = TimeSpan.FromMilliseconds(35) };
    private bool draggingFrame;

    /// <summary>Ramka nad miniaturami nie przejmuje zdarzeń myszy.</summary>
    private sealed class SelectionFrame(GalleryPanel panel) : Adorner(panel)
    {
        internal Rect Area { get; set; }
        protected override void OnRender(DrawingContext dc)
        {
            dc.PushClip(new RectangleGeometry(new Rect(AdornedElement.RenderSize)));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(52, 88, 132, 255)),
                new Pen(SystemColors.HighlightBrush, 1), Area);
            dc.Pop();
        }
    }

    private void EnableMarquee()
    {
        edgeScroll.Tick += (_, _) =>
        {
            if (marquee?.AdornedElement is not GalleryPanel panel || Mouse.LeftButton != MouseButtonState.Pressed)
            {
                FinishMarquee();
                return;
            }
            var point = Mouse.GetPosition(panel);
            double distance = EdgeDistance(point.Y, panel.ViewportHeight);
            if (distance == 0) return;
            panel.SetVerticalOffset(panel.VerticalOffset + distance);
            UpdateMarquee(panel, point);
        };
        Lista.Unloaded += (_, _) => FinishMarquee();
        Lista.PreviewMouseMove += (_, e) =>
        {
            if (marquee?.AdornedElement is not GalleryPanel panel) return;
            e.Handled = true;
            if (e.LeftButton != MouseButtonState.Pressed) { FinishMarquee(); return; }
            UpdateMarquee(panel, e.GetPosition(panel));
        };
        Lista.LostMouseCapture += (_, _) => FinishMarquee();
        Lista.PreviewKeyDown += (_, e) =>
        {
            if (marquee == null || e.Key != Key.Escape) return;
            ApplySelection(initial);
            FinishMarquee();
            e.Handled = true;
        };
    }

    /// <summary>Rozpoczyna wybór tylko na tle, pozostawiając zdjęciom przeciąganie plików.</summary>
    private bool TryStartMarquee(MouseButtonEventArgs e)
    {
        if (ListHeader.Visibility == Visibility.Visible || e.ClickCount != 1 ||
            Lista.GetGalleryPanel() is not { } panel || AdornerLayer.GetAdornerLayer(panel) is not { } layer)
            return false;
        Point point = e.GetPosition(panel);
        if (!new Rect(panel.RenderSize).Contains(point) || Lista.GetListBoxItem(e.GetPosition(Lista)) != null ||
            !Lista.CaptureMouse()) return false;
        Lista.Focus();
        initial = Lista.SelectedItems.OfType<Photo>().ToHashSet();
        anchor = new Point(point.X, point.Y + panel.VerticalOffset);
        marquee = new SelectionFrame(panel) { IsHitTestVisible = false };
        layer.Add(marquee);
        Lista.SelectionMode = SelectionMode.Extended;
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) Lista.UnselectAll();
        e.Handled = true;
        return true;
    }

    private void UpdateMarquee(GalleryPanel panel, Point point)
    {
        if (marquee == null) return;
        var area = new Rect(new Point(anchor.X, anchor.Y - panel.VerticalOffset), point);
        if (!draggingFrame)
        {
            if (area.Width < SystemParameters.MinimumHorizontalDragDistance &&
                area.Height < SystemParameters.MinimumVerticalDragDistance) return;
            draggingFrame = true;
            edgeScroll.Start();
        }
        marquee.Area = area;
        marquee.InvalidateVisual();
        area.Offset(0, panel.VerticalOffset);
        SelectArea(panel, area, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
    }

    internal static double EdgeDistance(double y, double height)
    {
        double edge = Math.Min(36, height / 3);
        return Math.Clamp(y - Math.Clamp(y, edge, height - edge), -42, 42);
    }

    internal void SelectArea(GalleryPanel panel, Rect area, bool additive)
    {
        HashSet<Photo> hits = additive ? new(initial) : [];
        foreach (int i in panel.Intersections(area))
            if (i < Lista.Items.Count && Lista.Items[i] is Photo photo) hits.Add(photo);
        ApplySelection(hits);
    }

    private void ApplySelection(HashSet<Photo> hits)
    {
        var current = Lista.SelectedItems.OfType<Photo>().ToHashSet();
        foreach (var photo in current.Except(hits)) Lista.SelectedItems.Remove(photo);
        foreach (var photo in hits.Except(current)) Lista.SelectedItems.Add(photo);
    }

    private void FinishMarquee()
    {
        if (marquee is not { } frame) return;
        marquee = null;
        edgeScroll.Stop();
        draggingFrame = false;
        AdornerLayer.GetAdornerLayer(frame.AdornedElement)?.Remove(frame);
        initial.Clear();
        if (Lista.IsMouseCaptured) Lista.ReleaseMouseCapture();
    }

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    /// <summary>Drugie pojedyncze kliknięcie nazwy czeka na wykluczenie dwukliku.</summary>
    private void EnableRowEditing()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(GetDoubleClickTime()) };
        TextBlock? candidate = null;
        Photo? lastClick = null;
        Point down = default;
        void Cancel()
        {
            timer.Stop();
            candidate = null;
        }
        timer.Tick += (_, _) =>
        {
            var label = candidate;
            Cancel();
            if (label is { IsVisible: true } && Lista.IsKeyboardFocusWithin &&
                Lista.SelectedItem == label.DataContext && Lista.SelectedItems.Count == 1 &&
                Lista.ContainerFromElement(label).FindTextBox() is TextBox box) TextBoxActivate(box);
        };
        Lista.PreviewMouseDown += (_, e) =>
        {
            Cancel();
            var previous = lastClick;
            lastClick = null;
            if (edit || e.ClickCount != 1 || e.ChangedButton != MouseButton.Left ||
                Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is not DependencyObject source ||
                Lista.ContainerFromElement(source) is not ListBoxItem { DataContext: Photo row }) return;
            lastClick = row;
            if (previous != row || Lista.SelectedItems.Count != 1 ||
                e.OriginalSource is not TextBlock { Name: "FileCaption" } label ||
                label.DataContext != Lista.SelectedItem) return;
            candidate = label;
            down = e.GetPosition(Lista);
        };
        Lista.PreviewMouseMove += (_, e) =>
        {
            if (candidate == null || e.LeftButton != MouseButtonState.Pressed) return;
            var delta = e.GetPosition(Lista) - down;
            if (Math.Abs(delta.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(delta.Y) >= SystemParameters.MinimumVerticalDragDistance) Cancel();
        };
        Lista.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (candidate != null && e.OriginalSource == candidate) timer.Start();
            else Cancel();
        };
        Lista.PreviewKeyDown += (_, e) =>
        {
            Cancel();
            lastClick = null;
            if (!edit && e.Key == Key.F2 && Lista.SelectedItems.Count == 1 &&
                Lista.ItemContainerGenerator.ContainerFromItem(Lista.SelectedItem).FindTextBox() is TextBox box)
            {
                TextBoxActivate(box);
                e.Handled = true;
            }
        };
        Lista.Unloaded += (_, _) => Cancel();
        Lista.ContextMenuOpening += (_, _) => Cancel();
    }
}
