global using Microsoft.VisualStudio.TestTools.UnitTesting;
global using poligon_pezeglądarka_grafiki.Model;
global using System.IO;

namespace BasicOperations;

public abstract class TemporaryFolder
{
    private DirectoryInfo root = null!;

    [TestInitialize]
    public void CreateFolder() => root = Directory.CreateTempSubdirectory("Poligon-test-");

    [TestCleanup]
    public void Cleanup() => root.Delete(true);

    protected string At(string name) => Path.Combine(root.FullName, name);
    protected string Folder(string name) => Directory.CreateDirectory(At(name)).FullName;

    protected string Write(string name, string content = "oryginał")
    {
        string path = At(name);
        File.WriteAllText(path, content);
        return path;
    }
}
