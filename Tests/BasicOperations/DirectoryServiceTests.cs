using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class DirectoryServiceTests : TemporaryFolder
{
    [TestMethod]
    public void ScanCountsMatchingFilesSeparatelyForEachFolder()
    {
        string root = Folder("album");
        Folder("album/sub");
        Write("album/image.JPG");
        Write("album/readme.txt");
        Write("album/sub/a.png");
        Write("album/sub/b.jpg");
        string[] extensions = [".jpg", ".png"];
        var tree = DirectoryService.ScanFolder(root, extensions);
        Assert.AreEqual(1, tree.CountFiles);
        Assert.AreEqual(DirectoryService.CountFiles(root, extensions), tree.CountFiles);
        var child = tree.Children.Single();
        Assert.AreSame(tree, child.Parent);
        Assert.AreEqual(2, child.CountFiles);
    }

    [TestMethod]
    public void ScanHonorsCancellation()
    {
        string root = Folder("album");
        Assert.ThrowsException<OperationCanceledException>(() =>
            DirectoryService.ScanFolder(root, [".jpg"], new CancellationToken(true)));
    }
}
