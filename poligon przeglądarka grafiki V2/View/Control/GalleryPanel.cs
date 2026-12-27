using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.ViewModel;

namespace poligon_pezeglądarka_grafiki.View.Control;

// Zachowujemy pozycje wszystkich miniatur, ale tworzymy kontrolki tylko
// dla widocznych wierszy i po jednym wierszu zapasu z każdej strony.
public sealed class GalleryPanel : VirtualizingPanel, IScrollInfo
{
    private Rect[] bounds = [];
    private int first;
    private double height;
    private bool captions;

    private void LayoutItems(ItemCollection items)
    {
        double x = 0, y = 0;
        double row = height + (captions ? 88 : 8);
        bounds = new Rect[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            double aspect = ((Photo)items[i]).ThumbnailAspect;
            double width = Math.Min(ViewportWidth, Math.Ceiling(aspect * height) + 8);
            if (x > 0 && x + width > ViewportWidth)
            {
                x = 0;
                y += row;
            }
            bounds[i] = new Rect(x, y, width, row);
            x += width;
        }
        ExtentHeight = items.Count == 0 ? 0 : y + row;
    }

    protected override Size MeasureOverride(Size size)
    {
        var owner = ItemsControl.GetItemsOwner(this);
        if (owner?.DataContext is not MainWindowViewModel vm ||
            !double.IsFinite(size.Width) || !double.IsFinite(size.Height)) return new Size();
        bool layout = bounds.Length != owner.Items.Count || ViewportWidth != size.Width ||
            height != vm.ThumbnailHeight || captions != vm.Writings || owner.Items.Count <= 100;
        ViewportWidth = size.Width;
        ViewportHeight = size.Height;
        height = Math.Max(1, vm.ThumbnailHeight);
        captions = vm.Writings;
        if (layout) LayoutItems(owner.Items);
        VerticalOffset = Clamp(VerticalOffset);
        ScrollOwner?.InvalidateScrollInfo();

        int start = 0;
        while (start < bounds.Length && bounds[start].Bottom < VerticalOffset - height - 88) start++;
        int end = start;
        while (end < bounds.Length && bounds[end].Top <= VerticalOffset + ViewportHeight + height + 88) end++;
        vm.Thumbnails?.SetViewport(Enumerable.Range(start, end - start).Select(i => (Photo)owner.Items[i]));
        Realize(start, end);
        return size;
    }

    private void Realize(int start, int end)
    {
        var children = InternalChildren;
        var generator = ItemContainerGenerator;
        for (int i = children.Count - 1; i >= 0; i--)
        {
            var position = new GeneratorPosition(i, 0);
            int index = generator.IndexFromGeneratorPosition(position);
            if (index >= start && index < end) continue;
            generator.Remove(position, 1);
            RemoveInternalChildRange(i, 1);
        }

        first = start;
        if (start == end) return;
        var pos = generator.GeneratorPositionFromIndex(start);
        using (generator.StartAt(pos, GeneratorDirection.Forward, true))
        {
            for (int i = start; i < end; i++)
            {
                var child = (UIElement)generator.GenerateNext(out bool created);
                if (created)
                {
                    InsertInternalChild(i - start, child);
                    generator.PrepareItemContainer(child);
                }
                child.Measure(bounds[i].Size);
            }
        }
    }

    protected override Size ArrangeOverride(Size size)
    {
        for (int i = 0; i < InternalChildren.Count && first + i < bounds.Length; i++)
        {
            Rect rect = bounds[first + i];
            rect.Offset(0, -VerticalOffset);
            InternalChildren[i].Arrange(rect);
        }
        return size;
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        base.OnItemsChanged(sender, args);
        if (args.Action == NotifyCollectionChangedAction.Reset) VerticalOffset = 0;
        if (args.ItemUICount > 0 && args.Action is NotifyCollectionChangedAction.Remove
            or NotifyCollectionChangedAction.Replace or NotifyCollectionChangedAction.Move)
        {
            int index = args.Action == NotifyCollectionChangedAction.Move ? args.OldPosition.Index : args.Position.Index;
            RemoveInternalChildRange(index, args.ItemUICount);
        }
        bounds = [];
        InvalidateMeasure();
    }

    protected override void BringIndexIntoView(int index)
    {
        if (index < 0 || index >= bounds.Length) return;
        var rect = bounds[index];
        if (rect.Top < VerticalOffset) SetVerticalOffset(rect.Top);
        else if (rect.Bottom > VerticalOffset + ViewportHeight) SetVerticalOffset(rect.Bottom - ViewportHeight);
    }

    public Rect MakeVisible(Visual visual, Rect rectangle)
    {
        if (!IsAncestorOf(visual)) return Rect.Empty;
        var rect = visual.TransformToAncestor(this).TransformBounds(rectangle);
        double previous = VerticalOffset;
        if (rect.Top < 0) SetVerticalOffset(previous + rect.Top);
        else if (rect.Bottom > ViewportHeight) SetVerticalOffset(previous + rect.Bottom - ViewportHeight);
        rect.Offset(0, previous - VerticalOffset);
        return rect;
    }

    private double Clamp(double value) => Math.Clamp(value, 0, Math.Max(0, ExtentHeight - ViewportHeight));

    public void SetVerticalOffset(double offset)
    {
        double next = Clamp(offset);
        if (next == VerticalOffset) return;
        VerticalOffset = next;
        InvalidateMeasure();
        ScrollOwner?.InvalidateScrollInfo();
    }

    public ScrollViewer? ScrollOwner { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public bool CanHorizontallyScroll { get; set; }
    public double ExtentHeight { get; private set; }
    public double ExtentWidth => ViewportWidth;
    public double ViewportHeight { get; private set; }
    public double ViewportWidth { get; private set; }
    public double VerticalOffset { get; private set; }
    public double HorizontalOffset => 0;
    public void LineUp() => SetVerticalOffset(VerticalOffset - 32);
    public void LineDown() => SetVerticalOffset(VerticalOffset + 32);
    public void MouseWheelUp() => SetVerticalOffset(VerticalOffset - 96);
    public void MouseWheelDown() => SetVerticalOffset(VerticalOffset + 96);
    public void PageUp() => SetVerticalOffset(VerticalOffset - ViewportHeight);
    public void PageDown() => SetVerticalOffset(VerticalOffset + ViewportHeight);
    public void SetHorizontalOffset(double offset) { }
    public void LineLeft() { }
    public void LineRight() { }
    public void MouseWheelLeft() { }
    public void MouseWheelRight() { }
    public void PageLeft() { }
    public void PageRight() { }
}
