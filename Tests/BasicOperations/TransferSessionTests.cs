using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class TransferSessionTests : TemporaryFolder
{
    private static void Execute(TransferSession session, bool undo = false) =>
        session.Run(undo, CancellationToken.None, (_, _) => { });

    [TestMethod]
    public void ProgressRespectsThresholdAndSwitch()
    {
        string[] paths = [Write("a.jpg"), Write("b.jpg")];
        string target = Folder("cel");
        Assert.IsFalse(new TransferSession(paths, target, true, true, [], true, 3).Interactive);
        Assert.IsTrue(new TransferSession(paths, target, false, true, [], true, 2).Interactive);
        Assert.IsTrue(new TransferSession([paths[0]], target, true, true, [], true, 1).Interactive);
        Assert.IsTrue(new TransferSession([Folder("album")], target, true, true, [], true, 25).Interactive);
        Assert.IsFalse(new TransferSession([At("album")], target, true, true, [], false, 1).Interactive);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void CancelThenUndoPreservesNameCollision(bool copy)
    {
        string target = Folder("cel");
        string existing = Write("cel/a.jpg", "inne");
        string a = Write("a.jpg");
        string b = Write("b.jpg");
        var session = new TransferSession([a, b], target, copy, true, [".jpg"]);
        using var cancel = new CancellationTokenSource();
        Assert.ThrowsException<OperationCanceledException>(() =>
            session.Run(false, cancel.Token, (path, _) => { if (path == b) cancel.Cancel(); }));
        Assert.AreEqual(1, session.Changes.Count);
        Assert.AreEqual(copy, File.Exists(a));
        Assert.IsTrue(File.Exists(b));
        Execute(session, true);
        Assert.AreEqual(0, session.Changes.Count);
        Assert.IsTrue(File.Exists(a));
        Assert.AreEqual("inne", File.ReadAllText(existing));
        Assert.AreEqual(1, Directory.GetFiles(target).Length);
    }

    [TestMethod]
    public void CancelDuringDirectoryLeavesNoPartialCopy()
    {
        string source = Folder("album");
        string target = Folder("cel");
        Write("album/a.bin");
        Write("album/b.bin");
        var session = new TransferSession([source], target, true, true, []);
        using var cancel = new CancellationTokenSource();
        Assert.ThrowsException<OperationCanceledException>(() =>
            session.Run(false, cancel.Token, (path, _) => { if (path.EndsWith("b.bin")) cancel.Cancel(); }));
        Assert.AreEqual(0, Directory.GetFileSystemEntries(target).Length);
        Assert.AreEqual(2, Directory.GetFiles(source).Length);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FolderUndoRespectsConflictsAndCanRetry(bool copy)
    {
        string source = Folder("album");
        Folder("album/pusty");
        Write("album/plik");
        var session = new TransferSession([source], Folder("cel"), copy, true, []);
        Execute(session);
        Assert.AreEqual(1, session.Changes.Count);
        string conflict = Write(copy ? "cel/album/dodany" : "album", "inne");
        Execute(session, true);
        Assert.AreEqual(1, session.Errors.Count);
        Assert.AreEqual("inne", File.ReadAllText(conflict));
        File.Delete(conflict);
        Execute(session, true);
        Assert.AreEqual(0, session.Changes.Count, string.Join(" ", session.Errors));
        Assert.IsTrue(Directory.Exists(At("album/pusty")));
        Assert.IsTrue(File.Exists(At("album/plik")));
        Assert.IsFalse(Directory.Exists(At("cel/album")));
    }

    [TestMethod]
    public void UndoProtectsModifiedCopyEvenWithOriginalTimestamp()
    {
        var session = new TransferSession([Write("a.jpg", "abc"), Write("b.jpg")], Folder("cel"), true, true, [".jpg"]);
        Execute(session);
        string path = At("cel/a.jpg");
        var stamp = File.GetLastWriteTimeUtc(path);
        File.WriteAllText(path, "xyz");
        File.SetLastWriteTimeUtc(path, stamp);
        Execute(session, true);
        Assert.AreEqual("xyz", File.ReadAllText(path));
        Assert.IsFalse(File.Exists(At("cel/b.jpg")));
        Assert.AreEqual(1, session.Errors.Count);
    }
}
