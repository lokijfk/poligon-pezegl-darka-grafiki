using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class FileOperationServiceTests : TemporaryFolder
{
    [TestMethod]
    public void MovingInsideSameFolderDoesNotRenameImage()
    {
        string folder = Folder("album");
        string path = Write("album/image.JPG");
        Assert.IsNull(FileOperationService.TransferImage(path, folder + "\\", false, [".jpg"]));
        Assert.AreEqual(path.Replace('/', '\\'), Directory.GetFiles(folder).Single());
    }

    [TestMethod]
    public void UnsupportedFilesStayAtSource()
    {
        string folder = Folder("album");
        string path = Write("notes.txt");
        Assert.IsNull(FileOperationService.TransferImage(path, folder, false, [".jpg"]));
        Assert.IsTrue(File.Exists(path));
        Assert.AreEqual(0, Directory.GetFiles(folder).Length);
    }

    [TestMethod]
    public void NewFolderAvoidsExistingFilesAndDirectories()
    {
        string parent = Folder("album");
        Write("album/Nowy katalog");
        Folder("album/Nowy katalog (1)");
        string created = FileOperationService.CreateFolder(parent);
        Assert.AreEqual("Nowy katalog (2)", Path.GetFileName(created));
        Assert.IsTrue(Directory.Exists(created));
    }
}
