namespace BasicOperations;

[TestClass]
public sealed class InstallTests : TemporaryFolder
{
    private string Package()
    {
        string package = Folder("pakiet");
        Folder("pakiet/Config");
        Write("pakiet/Config/default.ini", "domyślne");
        foreach (string suffix in new[] { ".exe", ".dll", ".deps.json", ".runtimeconfig.json" })
            Write("pakiet/app" + suffix, "nowa wersja");
        return package;
    }

    [TestMethod]
    public void MigrationStagesSettingsAndNeverReplacesExistingFolder()
    {
        var source = Package();
        string ini = Write("old.ini", "[General]\nExtension=.jpe,.qoi");
        SafeFiles.Install(source, At("nowy"), "app", [], out _, fresh: true, settings: ini);
        Assert.AreEqual(File.ReadAllText(ini), File.ReadAllText(At("nowy/app.ini")));
        var own = Write("nowy/zdjęcie.jpg");
        Assert.ThrowsException<IOException>(() => SafeFiles.Install(source, At("nowy"), "app", [], out _, fresh: true));
        Assert.AreEqual("oryginał", File.ReadAllText(own));
        Assert.ThrowsException<IOException>(() => SafeFiles.Install(source, At("brak"), "app", [], out _, fresh: true, settings: At("missing.ini")));
        Assert.IsFalse(Directory.Exists(At("brak")));
    }

    [TestMethod]
    public void FreshInstallCopiesDependenciesAndResources()
    {
        string source = Package();
        Write("pakiet/extra.dll");
        Folder("pakiet/Img");
        Write("pakiet/Img/icon.png");
        string exe = SafeFiles.Install(source, At("cel"), "app");
        Assert.AreEqual("nowa wersja", File.ReadAllText(exe));
        Assert.AreEqual("domyślne", File.ReadAllText(At("cel/Config/default.ini")));
        Assert.IsTrue(File.Exists(At("cel/extra.dll")));
        Assert.IsTrue(File.Exists(At("cel/Img/icon.png")));
        Assert.IsTrue(File.Exists(At("pakiet/app.exe")));
    }

    [TestMethod]
    [DataRow("app.exe")]
    [DataRow("app.dll")]
    [DataRow("app.deps.json")]
    [DataRow("app.runtimeconfig.json")]
    [DataRow("Config/default.ini")]
    public void IncompleteUpdateKeepsInstalledFiles(string missing)
    {
        string source = Package();
        File.Delete(Path.Combine(source, missing));
        string target = Folder("cel");
        string old = Write("cel/app.exe", "stara wersja");
        string settings = Write("cel/app.ini", "ustawienia");
        Assert.ThrowsException<IOException>(() => SafeFiles.Install(source, target, "app"));
        Assert.AreEqual("stara wersja", File.ReadAllText(old));
        Assert.AreEqual("ustawienia", File.ReadAllText(settings));
    }

    [TestMethod]
    public void UpdateKeepsSettingsAndBackup()
    {
        string source = Package();
        string target = Folder("cel");
        Write("cel/app.exe", "stara wersja");
        Write("cel/app.ini", "ustawienia");
        SafeFiles.Install(source, target, "app");
        var backup = Directory.GetDirectories(At("."), "cel.backup-*").Single();
        Assert.AreEqual("stara wersja", File.ReadAllText(Path.Combine(backup, "app.exe")));
        Assert.AreEqual("nowa wersja", File.ReadAllText(At("cel/app.exe")));
        Assert.AreEqual("ustawienia", File.ReadAllText(At("cel/app.ini")));
    }

    [TestMethod]
    public void RejectsUpdateFromInsideInstallation()
    {
        string source = Package();
        Assert.ThrowsException<IOException>(() => SafeFiles.Install(At("pakiet/Config"), source, "app"));
        Assert.AreEqual("nowa wersja", File.ReadAllText(At("pakiet/app.exe")));
    }
}
