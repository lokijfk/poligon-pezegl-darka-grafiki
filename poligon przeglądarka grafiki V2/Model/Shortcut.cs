

using System.Runtime.InteropServices;

namespace poligon_pezeglądarka_grafiki.Model;


/// <summary>Tworzy skróty Windows za pośrednictwem WScript.Shell.</summary>
public class Shortcut
{

    /// <summary>Typ COM powłoki Windows Script Host.</summary>
    private static readonly Type m_type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new PlatformNotSupportedException(Txt.Get("Message.WscriptShellIsMissing"));
    /// <summary>Instancja powłoki tworząca skróty.</summary>
    private static readonly object m_shell = Activator.CreateInstance(m_type) ?? throw new InvalidOperationException(Txt.Get("Message.CouldNotStartWscriptShell"));

    /// <summary>Interfejs COM właściwości skrótu Windows.</summary>
    [ComImport, TypeLibType((short)0x1040), Guid("F935DC23-1CF0-11D0-ADB9-00C04FD58A0B")]
    private interface IWshShortcut
    {
        /// <summary>Pełna ścieżka pliku skrótu.</summary>
        [DispId(0)]
        string FullName { [return: MarshalAs(UnmanagedType.BStr)][DispId(0)] get; }
        /// <summary>Argumenty przekazywane programowi.</summary>
        [DispId(0x3e8)]
        string Arguments { [return: MarshalAs(UnmanagedType.BStr)][DispId(0x3e8)] get; [param: In, MarshalAs(UnmanagedType.BStr)][DispId(0x3e8)] set; }
        /// <summary>Opis skrótu.</summary>
        [DispId(0x3e9)]
        string Description { [return: MarshalAs(UnmanagedType.BStr)][DispId(0x3e9)] get; [param: In, MarshalAs(UnmanagedType.BStr)][DispId(0x3e9)] set; }
        /// <summary>Kombinacja klawiszy uruchamiająca skrót.</summary>
        [DispId(0x3ea)]
        string Hotkey { [return: MarshalAs(UnmanagedType.BStr)][DispId(0x3ea)] get; [param: In, MarshalAs(UnmanagedType.BStr)][DispId(0x3ea)] set; }
        /// <summary>Lokalizacja ikony.</summary>
        [DispId(0x3eb)]
        string IconLocation { [return: MarshalAs(UnmanagedType.BStr)][DispId(0x3eb)] get; [param: In, MarshalAs(UnmanagedType.BStr)][DispId(0x3eb)] set; }
        /// <summary>Ścieżka względna celu.</summary>
        [DispId(0x3ec)]
        string RelativePath { [param: In, MarshalAs(UnmanagedType.BStr)][DispId(0x3ec)] set; }
        /// <summary>Ścieżka uruchamianego pliku.</summary>
        [DispId(0x3ed)]
        string TargetPath { [return: MarshalAs(UnmanagedType.BStr)][DispId(0x3ed)] get; [param: In, MarshalAs(UnmanagedType.BStr)][DispId(0x3ed)] set; }
        /// <summary>Początkowy stan okna programu.</summary>
        [DispId(0x3ee)]
        int WindowStyle { [DispId(0x3ee)] get; [param: In][DispId(0x3ee)] set; }
        /// <summary>Katalog roboczy programu.</summary>
        [DispId(0x3ef)]
        string WorkingDirectory { [return: MarshalAs(UnmanagedType.BStr)][DispId(0x3ef)] get; [param: In, MarshalAs(UnmanagedType.BStr)][DispId(0x3ef)] set; }
        /// <summary>Wczytuje istniejący skrót.</summary>
        [TypeLibFunc((short)0x40), DispId(0x7d0)]
        void Load([In, MarshalAs(UnmanagedType.BStr)] string PathLink);
        /// <summary>Zapisuje właściwości skrótu na dysku.</summary>
        [DispId(0x7d1)]
        void Save();
    }

    /// <summary>Odczytuje cel istniejącego skrótu bez zapisywania go na pulpicie.</summary>
    internal static string Target(string path)
    {
        var link = m_type.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, m_shell, [path])
            as IWshShortcut ?? throw new InvalidOperationException(Txt.Get("Message.CouldNotCreateShortcut"));
        try { return link.TargetPath; }
        finally { Marshal.ReleaseComObject(link); }
    }

    /// <summary>Tworzy plik skrótu z podanymi argumentami i ikoną.</summary>
    public static void Create(string fileName, string targetPath, string arguments, string workingDirectory, string description, string hotkey, string iconPath)
    {
        var shortcut = m_type.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, m_shell, new object[] { fileName })
            as IWshShortcut ?? throw new InvalidOperationException(Txt.Get("Message.CouldNotCreateShortcut"));
        shortcut.Description = description;
        shortcut.Hotkey = hotkey;//jak to zmienić??
        shortcut.TargetPath = targetPath;
        shortcut.WorkingDirectory = workingDirectory;
        shortcut.Arguments = arguments;
        if (!string.IsNullOrEmpty(iconPath))
            shortcut.IconLocation = iconPath;
        shortcut.Save();
    }
}
