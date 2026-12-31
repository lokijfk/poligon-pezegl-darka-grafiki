using System;
using System.Runtime.InteropServices;

namespace BasicOperations;

[TestClass]
public sealed class WindowsSuggestionTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>Opcjonalny test tylko do odczytu. Wymaga zarejestrowanej aplikacji w bieżącym profilu.</summary>
    [TestMethod]
    public void RegisteredFormatsAreOfferedByWindows()
    {
        if (Environment.GetEnvironmentVariable("POLIGON_TEST_HANDLERS") != "1")
            Assert.Inconclusive("Test wymaga rejestracji Poligonu i POLIGON_TEST_HANDLERS=1.");
        var registered = ImageAssociations.ForCurrentUser().List().Where(e => e.Enabled).ToArray();
        Assert.IsTrue(registered.Length > 0);
        var absent = registered.Where(e => !Proposed(e.Extension)).Select(e => e.Extension).ToArray();
        TestContext.WriteLine($"Windows proponuje Poligon dla {registered.Length - absent.Length} z {registered.Length} rozszerzeń");
        Assert.AreEqual(0, absent.Length, string.Join(", ", absent));
    }

    [ComImport, Guid("F04061AC-1659-4a3f-A954-775AA57FC083"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface Handler
    {
        [PreserveSig] int GetName([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int GetUIName([MarshalAs(UnmanagedType.LPWStr)] out string value);
    }

    [ComImport, Guid("973810ae-9599-4b88-9e4d-6ee98c9552da"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface Handlers
    {
        [PreserveSig] int Next(int count, out Handler value, out int fetched);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHAssocEnumHandlers(string ext, int filter, out Handlers result);

    private static bool Proposed(string extension)
    {
        const int recommended = 1;
        if (SHAssocEnumHandlers(extension, recommended, out var handlers) != 0) return false;
        while (handlers.Next(1, out var handler, out int fetched) == 0 && fetched == 1)
        {
            handler.GetName(out string app);
            handler.GetUIName(out string display);
            if (string.Equals(display, ImageAssociations.Name, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(app), BrokerFile.GetProjectName + ".exe", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
