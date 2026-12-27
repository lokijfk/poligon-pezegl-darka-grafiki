using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace poligon_pezeglądarka_grafiki.View;

/// <summary>Ustawia okno bez ramek w fizycznych granicach wybranego monitora.</summary>
internal static class FullscreenMonitor
{
    /// <summary>Prostokąt ekranu w przestrzeni pulpitu wirtualnego Windows.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds
    {
        public int Left, Top, Right, Bottom;
    }

    /// <summary>Odbiera uchwyt i granice kolejnego ekranu.</summary>
    private delegate bool MonitorCallback(nint handle, nint dc, ref Bounds bounds, nint data);

    /// <summary>Wylicza aktywne monitory bez przycinania do obszaru roboczego.</summary>
    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);

    /// <summary>Zwraca monitor zawierający największą część okna.</summary>
    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    /// <summary>Zmienia położenie bez wymuszania trybu zawsze na wierzchu.</summary>
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    /// <summary>Wybiera ekran właściciela lub przechodzi cyklicznie do następnego monitora.</summary>
    internal static int Place(Window window, bool next)
    {
        var screens = new List<(nint Handle, Bounds Area)>();
        EnumDisplayMonitors(0, 0, (nint handle, nint dc, ref Bounds area, nint data) =>
        {
            screens.Add((handle, area));
            return true;
        }, 0);
        if (screens.Count == 0) return 0;
        var hwnd = new WindowInteropHelper(window).Handle;
        var reference = !next && window.Owner != null ? new WindowInteropHelper(window.Owner).Handle : hwnd;
        var current = MonitorFromWindow(reference, 2);
        int index = Math.Max(0, screens.FindIndex(item => item.Handle == current));
        var target = screens[(index + (next ? 1 : 0)) % screens.Count].Area;
        const uint keepZOrder = 0x0004;
        SetWindowPos(hwnd, 0, target.Left, target.Top, target.Right - target.Left,
            target.Bottom - target.Top, keepZOrder);
        return screens.Count;
    }

    /// <summary>Zwraca uchwyt ekranu zajmowanego przez okno podglądu.</summary>
    internal static nint Current(Window window)
    {
        return MonitorFromWindow(new WindowInteropHelper(window).Handle, 2);
    }
}
