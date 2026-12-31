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
/// <summary>Układa miniatury w wierszach i tworzy kontrolki tylko dla potrzebnego fragmentu listy.</summary>
public sealed class GalleryPanel : VirtualizingPanel, IScrollInfo
{
    /// <summary>Prostokąty wszystkich wczytanych zdjęć w układzie panelu.</summary>
    private Rect[] bounds = [];

    /// <summary>Pomija odstępy między kafelkami również poza widocznym obszarem.</summary>
    internal IEnumerable<int> Intersections(Rect area)
    {
        for (int i = 0; i < layoutCount; i++)
        {
            Rect tile = bounds[i];
            if (tile.Top > area.Bottom) yield break;
            if (tile.Bottom < area.Top) continue;
            tile.Inflate(-3, -2);
            if (tile.IntersectsWith(area)) yield return i;
        }
    }
    private int layoutCount;
    /// <summary>Indeks pierwszego utworzonego kontenera.</summary>
    private int first;
    /// <summary>Wysokość używana do wyliczenia układu.</summary>
    private double height;
    /// <summary>Wysokość zarezerwowana na podpis w bieżącym trybie.</summary>
    private double captionHeight;

    /// <summary>Wyznacza pozycje na podstawie proporcji zdjęć i szerokości widoku.</summary>
    private void LayoutItems(ItemCollection items, bool details)
    {
        double x = 0, y = 0;
        double row = height + captionHeight + 8;
        // Zachowaj bufor geometrii między kolejnymi partiami zdjęć.
        if (bounds.Length < items.Count || bounds.Length > Math.Max(512, items.Count * 4))
            bounds = new Rect[Math.Max(items.Count, bounds.Length < items.Count ? bounds.Length * 2 : 0)];
        layoutCount = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            double aspect = ((Photo)items[i]).ThumbnailAspect;
            double width = details ? ExtentWidth : Math.Min(ViewportWidth, Math.Ceiling(aspect * height) + 8);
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

    /// <summary>Oblicza zakres widocznych elementów oraz wymiary przewijanej zawartości.</summary>
    protected override Size MeasureOverride(Size size)
    {
        var owner = ItemsControl.GetItemsOwner(this);
        if (owner?.DataContext is not MainWindowViewModel vm ||
            !double.IsFinite(size.Width) || !double.IsFinite(size.Height)) return new Size();
        bool details = vm.SelectedView == "FList";
        double nextHeight = details ? 40 : Math.Max(1, vm.ThumbnailHeight);
        double nextCaptionHeight = details || !vm.Writings ? 0 : vm.Preferences.SingleLineCaptions ? 28 : 80;
        double width = details && owner.Tag is double columns ? Math.Max(columns, size.Width) : size.Width;
        bool layout = layoutCount != owner.Items.Count || ViewportWidth != size.Width || ExtentWidth != width ||
            height != nextHeight || captionHeight != nextCaptionHeight || owner.Items.Count <= 100;
        ViewportWidth = size.Width;
        ExtentWidth = width;
        HorizontalOffset = Math.Min(HorizontalOffset, width - size.Width);
        ViewportHeight = size.Height;
        height = nextHeight;
        captionHeight = nextCaptionHeight;
        if (layout) LayoutItems(owner.Items, details);
        VerticalOffset = Clamp(VerticalOffset);
        ScrollOwner?.InvalidateScrollInfo();

        int start = 0;
        while (start < layoutCount && bounds[start].Bottom < VerticalOffset - height - 88) start++;
        int end = start;
        while (end < layoutCount && bounds[end].Top <= VerticalOffset + ViewportHeight + height + 88) end++;
        vm.Thumbnails?.SetViewport(Enumerable.Range(start, end - start).Select(i => (Photo)owner.Items[i]));
        Realize(start, end);
        return size;
    }

    /// <summary>Uzgadnia kontenery WPF z wymaganym zakresem indeksów.</summary>
    /// <param name="start">Indeks pierwszego potrzebnego kontenera.</param>
    /// <param name="end">Indeks za ostatnim potrzebnym kontenerem.</param>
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

    /// <summary>Rozmieszcza utworzone kontenery z uwzględnieniem przewinięcia.</summary>
    protected override Size ArrangeOverride(Size size)
    {
        for (int i = 0; i < InternalChildren.Count && first + i < layoutCount; i++)
        {
            Rect rect = bounds[first + i];
            rect.Offset(-HorizontalOffset, -VerticalOffset);
            InternalChildren[i].Arrange(rect);
        }
        return size;
    }

    /// <summary>Reaguje na zmianę kolekcji zdjęć.</summary>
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
        layoutCount = 0;
        InvalidateMeasure();
    }

    /// <summary>Przewija panel do elementu o podanym indeksie.</summary>
    protected override void BringIndexIntoView(int index)
    {
        if (index < 0 || index >= layoutCount) return;
        var rect = bounds[index];
        if (rect.Top < VerticalOffset) SetVerticalOffset(rect.Top);
        else if (rect.Bottom > VerticalOffset + ViewportHeight) SetVerticalOffset(rect.Bottom - ViewportHeight);
    }

    /// <summary>Uwidacznia wskazany fragment kontrolki.</summary>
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

    /// <summary>Ogranicza przesunięcie do zakresu przewijania.</summary>
    private double Clamp(double value) => Math.Clamp(value, 0, Math.Max(0, ExtentHeight - ViewportHeight));

    /// <summary>Zapamiętuje pierwszy częściowo widoczny wiersz i ułamek schowany nad oknem.</summary>
    internal (int Index, double Fraction, int Count)? GetPosition()
    {
        int top = 0;
        while (top < layoutCount && bounds[top].Bottom <= VerticalOffset) top++;
        if (top == layoutCount) return null;
        int end = top + 1;
        while (end < layoutCount && bounds[end].Top < VerticalOffset + ViewportHeight) end++;
        return (top, Math.Clamp((VerticalOffset - bounds[top].Top) / bounds[top].Height, 0, 1), end - top);
    }

    internal void RestorePosition(int index, double fraction)
    {
        if (index >= 0 && index < layoutCount)
            SetVerticalOffset(bounds[index].Top + fraction * bounds[index].Height);
    }

    /// <summary>Zmienia położenie widoku i zleca aktualizację układu.</summary>
    public void SetVerticalOffset(double offset)
    {
        double next = Clamp(offset);
        if (next == VerticalOffset) return;
        VerticalOffset = next;
        InvalidateMeasure();
        ScrollOwner?.InvalidateScrollInfo();
    }

    /// <summary>Kontrolka zarządzająca paskami przewijania.</summary>
    public ScrollViewer? ScrollOwner { get; set; }
    /// <summary>Zezwolenie na przewijanie pionowe.</summary>
    public bool CanVerticallyScroll { get; set; }
    /// <summary>Flaga interfejsu WPF dla przewijania poziomego.</summary>
    public bool CanHorizontallyScroll { get; set; }
    /// <summary>Wysokość całej zawartości.</summary>
    public double ExtentHeight { get; private set; }
    /// <summary>Szerokość zawartości dopasowana do widoku.</summary>
    public double ExtentWidth { get; private set; }
    /// <summary>Wysokość widocznego obszaru.</summary>
    public double ViewportHeight { get; private set; }
    /// <summary>Dostępna szerokość wiersza.</summary>
    public double ViewportWidth { get; private set; }
    /// <summary>Odległość od początku zawartości w pionie.</summary>
    public double VerticalOffset { get; private set; }
    /// <summary>Przesunięcie szerokiej listy plików.</summary>
    public double HorizontalOffset { get; private set; }
    /// <summary>Przewija o mały krok w górę.</summary>
    public void LineUp() => SetVerticalOffset(VerticalOffset - 32);
    /// <summary>Przewija o mały krok w dół.</summary>
    public void LineDown() => SetVerticalOffset(VerticalOffset + 32);
    /// <summary>Przewija w górę kółkiem myszy.</summary>
    public void MouseWheelUp() => SetVerticalOffset(VerticalOffset - 96);
    /// <summary>Przewija w dół kółkiem myszy.</summary>
    public void MouseWheelDown() => SetVerticalOffset(VerticalOffset + 96);
    /// <summary>Cofa o wysokość widoku.</summary>
    public void PageUp() => SetVerticalOffset(VerticalOffset - ViewportHeight);
    /// <summary>Przesuwa o wysokość widoku w dół.</summary>
    public void PageDown() => SetVerticalOffset(VerticalOffset + ViewportHeight);
    /// <inheritdoc/>
    public void SetHorizontalOffset(double offset)
    {
        HorizontalOffset = Math.Clamp(offset, 0, Math.Max(0, ExtentWidth - ViewportWidth));
        InvalidateArrange();
        ScrollOwner?.InvalidateScrollInfo();
    }
    /// <inheritdoc/>
    public void LineLeft() => SetHorizontalOffset(HorizontalOffset - 32);
    /// <inheritdoc/>
    public void LineRight() => SetHorizontalOffset(HorizontalOffset + 32);
    /// <inheritdoc/>
    public void MouseWheelLeft() => LineLeft();
    /// <inheritdoc/>
    public void MouseWheelRight() => LineRight();
    /// <inheritdoc/>
    public void PageLeft() => SetHorizontalOffset(HorizontalOffset - ViewportWidth);
    /// <inheritdoc/>
    public void PageRight() => SetHorizontalOffset(HorizontalOffset + ViewportWidth);
}
