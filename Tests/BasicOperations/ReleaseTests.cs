using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class ReleaseTests : TemporaryFolder
{
    private string Package()
    {
        string package = Folder("pakiet");
        Folder("pakiet/Config");
        Write("pakiet/Config/default.ini");
        foreach (var file in InstallationService.Dependencies.Concat(
            ["app.exe", "app.dll", "app.runtimeconfig.json", "app.deps.json"]))
            Write("pakiet/" + file);
        return package;
    }

    [TestMethod]
    public void MissingDependencyCannotReplaceWorkingInstallation()
    {
        string source = Package();
        string target = Folder("cel");
        string old = Write("cel/app.exe", "poprzedni");
        Write("cel/app.ini");
        Assert.IsFalse(InstallationService.Complete(target, "app"));
        Assert.IsTrue(InstallationService.Complete(source, "app"));
        File.Delete(Path.Combine(source, InstallationService.Dependencies.First()));
        Assert.IsFalse(InstallationService.Complete(source, "app"));
        Assert.ThrowsExactly<IOException>(() => SafeFiles.Install(source, target, "app", InstallationService.Dependencies));
        Assert.AreEqual("poprzedni", File.ReadAllText(old));
    }

    [TestMethod]
    public void InstallSkipsStrayDllAndUninstallPreservesPersonalFiles()
    {
        var source = Package();
        Write("pakiet/obca.dll");
        string target = At("cel");
        SafeFiles.Install(source, target, "app", InstallationService.Dependencies);
        Assert.IsTrue(InstallationService.Complete(target, "app"));
        Assert.IsFalse(File.Exists(At("cel/obca.dll")));
        Write("cel/app.ini");
        Write("cel/zdjęcie.png");
        Write("cel/Config/własny.ini");
        var files = InstallationService.ProgramFiles(target, "app").ToArray();
        Assert.AreEqual(InstallationService.Dependencies.Length + 5, files.Length);
        Assert.IsTrue(files.Contains(At(Path.Combine("cel", "app.exe"))));
        Assert.IsFalse(files.Any(file => file.EndsWith("app.ini") || file.EndsWith(".png") || file.EndsWith("własny.ini")));
    }

    [TestMethod]
    public void FailureToWriteLogDoesNotCauseAnotherCrash()
    {
        string invalid = Write("zajęta-nazwa");
        Assert.IsNull(Log.TryWrite(LogLevel.Critical, "awaria", invalid));
        var log = Log.TryWrite(LogLevel.Error, "test zapisu", At("Log"));
        Assert.IsNotNull(log);
        StringAssert.Contains(File.ReadAllText(log), "[Error] test zapisu");
    }
}
