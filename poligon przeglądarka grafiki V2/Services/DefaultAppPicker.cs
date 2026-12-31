using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Wywołuje systemowy wybór dla jednego rozszerzenia. Tylko Windows zapisuje decyzję użytkownika.</summary>
internal static class DefaultAppPicker
{
    // Nieudokumentowany interfejs używany też w Chromium (base/win/default_apps_util.cc).
    // Po zmianach w Windows może być niedostępny. Wtedy otwieramy standardową kartę aplikacji.
    [ComImport, Guid("6A283FE2-ECFA-4599-91C4-E80957137B26"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IOpenWithLauncher
    {
        [PreserveSig]
        int Launch(nint owner, [MarshalAs(UnmanagedType.LPWStr)] string extension, int options);
    }

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IOpenWithLauncher? launcher);

    [DllImport("ole32.dll")]
    private static extern int CoAllowSetForegroundWindow([MarshalAs(UnmanagedType.IUnknown)] object instance, nint reserved);

    internal static bool TryShow(string extension)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10) || !ImageAssociations.Extensions.Contains(extension) ||
            Application.Current?.MainWindow is not Window window) return false;

        IOpenWithLauncher? launcher = null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\OpenWith");
            if (!Guid.TryParse(key?.GetValue("OpenWithLauncher") as string, out var clsid)) return false;
            const uint localServer = 4;
            if (CoCreateInstance(clsid, 0, localServer, typeof(IOpenWithLauncher).GUID, out launcher) < 0 ||
                launcher == null) return false;

            _ = CoAllowSetForegroundWindow(launcher, 0);
            const int chooseDefaultForExtension = 0x2004;
            int result = launcher.Launch(new WindowInteropHelper(window).Handle, extension, chooseDefaultForExtension);
            // Anulowanie nie powinno powodować wyświetlenia kolejnego okna.
            return result >= 0 || result == unchecked((int)0x800704C7);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or System.IO.IOException
            or System.Security.SecurityException or EntryPointNotFoundException or InvalidCastException)
        {
            return false;
        }
        finally
        {
            if (launcher != null) Marshal.ReleaseComObject(launcher);
        }
    }
}
