namespace BasicOperations;

[TestClass]
public sealed class SettingsTests : TemporaryFolder
{
    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FirstStartUsesWindowsThemeAndKeepsLaterChoice(bool dark)
    {
        string path = At("profile.ini");
        var ini = BrokerIni.LoadSettings(path, null, () => dark);
        Assert.AreEqual(dark, new IniFile(path).GetBoolValue("Interface", "SwitchToggleButton"));
        ini.SetValue("Interface", "SwitchToggleButton", (!dark).ToString());
        var next = BrokerIni.LoadSettings(path, null, () => throw new AssertFailedException("Nadpisanie wyboru użytkownika"));
        Assert.AreEqual(!dark, next.GetBoolValue("Interface", "SwitchToggleButton"));
    }

    [TestMethod]
    public void UpgradeOnlyExpandsOriginalFilterOnce()
    {
        const string old = ".jpg,.jpeg,.bmp,.png,.webp,.avif";
        string path = Write("old.ini", "[General]\nExtension=" + old);
        var ini = BrokerIni.LoadSettings(path, null);
        Assert.AreEqual(BrokerIni.DefaultExtensions, ini.GetValue("General", "Extension"));
        ini.SetValue("General", "Extension", old);
        Assert.AreEqual(old, BrokerIni.LoadSettings(path, null).GetValue("General", "Extension"));
        string custom = Write("custom.ini", "[General]\nExtension=.png");
        Assert.AreEqual(".png", BrokerIni.LoadSettings(custom, null).GetValue("General", "Extension"));
    }

    [TestMethod]
    public void FirstLaunchImportsPreviousSettingsOnlyOnce()
    {
        string previous = Write("V1.ini", "[Interface]\nSelectedView=Gallery\n[Folders]\nPathFolderTree=Łódź\n");
        byte[] before = File.ReadAllBytes(previous);
        string current = At("V2/app.ini");
        var settings = BrokerIni.LoadSettings(current, previous);
        Assert.AreEqual("Gallery", settings.GetValue("Interface", "SelectedView"));
        Assert.AreEqual("Łódź", settings.GetValue("Folders", "PathFolderTree"));
        settings.SetValue("Interface", "SelectedView", "GalleryCan");
        Assert.AreEqual("GalleryCan", BrokerIni.LoadSettings(current, previous).GetValue("Interface", "SelectedView"));
        CollectionAssert.AreEqual(before, File.ReadAllBytes(previous));
    }

    [TestMethod]
    public void DefaultsRestoreMissingKeysWithoutOverwritingPreferences()
    {
        string path = Write("user.ini",
            "[Interface]\nVisibleFilesInTree=False\n[Folders]\nPathFolderTree=Łódź;Żywiec\n");
        var settings = new IniFile(path);
        var defaults = new IniFile(Path.Combine(AppContext.BaseDirectory, "Config", "default.ini"));
        settings.ApplyDefaults(defaults);
        settings.ApplyDefaults(defaults);
        settings.SaveIni();

        var reloaded = new IniFile(path);
        Assert.AreEqual("Welcome", reloaded.GetStringValue("Interface", "SelectedView"));
        Assert.AreEqual("False", reloaded.GetStringValue("Interface", "VisibleFilesInTree"));
        Assert.AreEqual("Łódź;Żywiec", reloaded.GetStringValue("Folders", "PathFolderTree"));
        var extensions = reloaded.GetStringValue("General", "Extension").Split(',');
        CollectionAssert.Contains(extensions, ".jpg");
        CollectionAssert.Contains(extensions, ".png");
    }

    [TestMethod]
    public void RoundTripPreservesEqualsSignsAndUnicode()
    {
        string path = At("ustawienia.ini");
        var settings = new IniFile(path);
        settings.SetValue("Folders", "PathFolderTree", @"C:\Zdjęcia\A=B;D:\Łódź");
        settings.SetValue("Interface", "SelectedView", "Gallery");
        var reloaded = new IniFile(path);
        Assert.AreEqual(@"C:\Zdjęcia\A=B;D:\Łódź", reloaded.GetStringValue("Folders", "PathFolderTree"));
        Assert.AreEqual("Gallery", reloaded.GetStringValue("Interface", "SelectedView"));
    }

    [TestMethod]
    public void SaveAsCreatesFolderAndKeepsOriginal()
    {
        string source = Write("a.ini", "[Interface]\nSelectedView=Welcome\n");
        var settings = new IniFile(source);
        settings.SaveAs(At("nowy/b.ini"));
        settings.SetValue("Interface", "SelectedView", "Gallery");
        Assert.AreEqual("Welcome", new IniFile(source).GetStringValue("Interface", "SelectedView"));
        Assert.AreEqual("Gallery", new IniFile(At("nowy/b.ini")).GetStringValue("Interface", "SelectedView"));
    }

    [TestMethod]
    public void ReadOnlyDoesNotChangeFile()
    {
        string path = Write("user.ini", "[Interface]\nSelectedView=Gallery\n");
        var before = File.ReadAllBytes(path);
        var settings = new IniFile(path) { ReadOnly = true };
        settings.SetValue("Interface", "SelectedView", "Settings");
        settings.SaveIni();
        CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
    }
}
