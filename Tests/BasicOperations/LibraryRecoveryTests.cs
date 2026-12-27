using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Text.Json;

namespace BasicOperations;

[TestClass]
public sealed class LibraryRecoveryTests : TemporaryFolder
{
    private PhotoLibrary Open() => new(At("biblioteka.json"));
    private static readonly BrowsingFilter Filter = new([".jpg", ".png"]);
    private static PhotoLabels Mark(PhotoLabels labels) => labels with
        { Rating = 5, Favorite = true, Albums = ["Podróże"], Tags = ["Łódź"] };

    private sealed class Answer(DialogChoice answer) : IDialogService
    {
        public DialogChoice Show(DialogViewModel model) => answer;
    }

    [TestMethod]
    public void ExportAndRestoreKeepEmptyAlbumsAndPreviousVersion()
    {
        var library = Open();
        string file = Write("zdjęcie.jpg");
        library.Update([file], Mark);
        library.EditAlbum(null, "Pusty");
        string copy = At("kopia.json");
        library.Export(copy);
        Assert.ThrowsException<IOException>(() => library.Export(copy));
        library.Update([file], p => p with { Rating = 2 });
        Assert.AreEqual(5, new PhotoLibrary(library.PreviousPath).Get(file).Rating);
        var previous = library.Restore(copy);
        Assert.AreEqual(2, new PhotoLibrary(previous!).Get(file).Rating);
        Assert.AreEqual(5, Open().Get(file).Rating);
        CollectionAssert.Contains(Open().Albums.ToArray(), "Pusty");
        Assert.AreEqual("oryginał", File.ReadAllText(file));
    }

    [TestMethod]
    public void UnrelatedMovesDoNotReplaceLastBackup()
    {
        var library = Open();
        string file = Write("a.png");
        library.Update([file], Mark);
        library.Update([file], p => p with { Rating = 1 });
        library.Relocate([(At("other.png"), At("new.png"))]);
        Assert.AreEqual(5, new PhotoLibrary(library.PreviousPath).Get(file).Rating);
        library.Restore(library.PreviousPath);
        Assert.AreEqual(5, Open().Get(file).Rating);
    }

    [TestMethod]
    public void CancelImportKeepsCurrentLibrary()
    {
        var library = Open();
        string file = Write("a.png");
        library.Update([file], Mark);
        library.Export(At("copy.json"));
        library.Update([file], p => p with { Rating = 1 });
        var model = new LibraryRecoveryViewModel(library, new Answer(DialogChoice.Cancel), Filter);
        model.Restore(At("copy.json"));
        Assert.IsFalse(model.Changed);
        Assert.AreEqual(1, Open().Get(file).Rating);
    }

    [TestMethod]
    public void InvalidOrIncompleteImportNeverReplacesCurrentData()
    {
        var library = Open();
        library.Update([Write("a.jpg")], Mark);
        var before = File.ReadAllBytes(At("biblioteka.json"));
        Assert.ThrowsException<JsonException>(() => library.Restore(Write("missing.json", "{}")));
        Assert.ThrowsException<InvalidDataException>(() =>
            library.Restore(Write("future.json", """{"Version":2,"Photos":{},"Albums":[]}""")));
        Assert.ThrowsException<JsonException>(() =>
            library.Restore(Write("duplicate.json", """{"Version":1,"Photos":{},"Photos":{},"Albums":[]}""")));
        CollectionAssert.AreEqual(before, File.ReadAllBytes(At("biblioteka.json")));
    }

    [TestMethod]
    public void DamagedCurrentFileCanBeRecoveredWithoutLosingItsBytes()
    {
        var library = Open();
        string file = Write("a.jpg");
        library.Update([file], Mark);
        library.Export(At("copy.json"));
        Write("biblioteka.json", "uszkodzona");
        library = Open();
        Assert.IsNotNull(library.Error);
        string previous = library.Restore(At("copy.json"))!;
        Assert.AreEqual("uszkodzona", File.ReadAllText(previous));
        Assert.IsNull(library.Error);
        Assert.IsTrue(library.Get(file).Favorite);
    }

    [TestMethod]
    public void RepairPreservesLabelsAndSkipsExistingLinksAndExcludedFolders()
    {
        var library = Open();
        string old = Write("a.jpg");
        string existing = Write("b.jpg");
        library.Update([old, existing], Mark);
        string folder = Folder("nowy");
        string target = Path.Combine(folder, "a.jpg");
        File.Move(old, target);
        string excluded = Folder("nowy/prywatne");
        Write("nowy/prywatne/a.jpg");
        var missing = library.Locate(folder, new([".jpg"], [excluded]), default).Single();
        Assert.AreEqual(old, missing.Original);
        Assert.AreEqual(target, missing.Candidates.Single());
        library.Repair([(old, target)]);
        Assert.IsTrue(Open().Get(old).IsEmpty);
        var labels = Open().Get(target);
        Assert.IsTrue(labels.Favorite && labels.Rating == 5 && labels.Tags.Single() == "Łódź" && labels.Albums.Single() == "Podróże");
        Assert.IsTrue(Open().Get(existing).Favorite);
        var backup = Directory.GetFiles(library.BackupFolder, "*przed-naprawa*").Single();
        Assert.IsTrue(new PhotoLibrary(backup).Get(old).Favorite);
        Assert.AreEqual("oryginał", File.ReadAllText(target));
        Assert.IsFalse(File.Exists(old));
    }

    [TestMethod]
    public void ConflictsAndStaleResultsAbortEntireRepair()
    {
        var library = Open();
        var a = At("old.jpg");
        var b = At("old2.jpg");
        var assigned = Write("assigned.jpg");
        library.Update([a, b, assigned], Mark);
        string file = Write("new.jpg");
        Assert.ThrowsException<IOException>(() => library.Repair([(a, file), (b, assigned)]));
        Assert.ThrowsException<IOException>(() => library.Repair([(a, file), (b, file)]));
        Assert.ThrowsException<IOException>(() => library.Repair([(a, At("missing.jpg"))]));
        Write("old.jpg");
        Assert.ThrowsException<IOException>(() => library.Repair([(a, file)]));
        Assert.IsTrue(Open().Get(file).IsEmpty && Open().Get(a).Favorite && Open().Get(b).Favorite);
    }

    [TestMethod]
    public async Task MultipleMatchesNeedManualSelectionAndConfirmation()
    {
        var library = Open();
        string old = At("a.jpg");
        library.Update([old], Mark);
        string root = Folder("folder");
        Folder("folder/sub");
        Write("folder/a.jpg");
        Write("folder/sub/a.jpg");
        string renamed = Write("folder/nowa.jpg");
        var model = new LibraryRecoveryViewModel(library, new Answer(DialogChoice.Cancel), Filter) { Folder = root };
        await model.ScanCommand.ExecuteAsync(null);
        var row = model.Rows.Single();
        model.SelectUniqueCommand.Execute(null);
        Assert.AreEqual(2, row.Candidates.Length);
        Assert.IsFalse(row.Approved);
        Assert.IsNull(row.Target);
        row.Choose(renamed);
        model.RepairCommand.Execute(null);
        Assert.IsFalse(model.Changed);
        Assert.IsTrue(Open().Get(old).Favorite);
        var accepted = new LibraryRecoveryViewModel(library, new Answer(DialogChoice.Accept), Filter) { Rows = [row] };
        accepted.RepairCommand.Execute(null);
        Assert.IsTrue(accepted.Changed && Open().Get(renamed).Favorite);
    }

    [TestMethod]
    public void FailedBackupBlocksModificationAndCancelledScanDoesNotWrite()
    {
        string file = Write("a.jpg");
        var library = Open();
        library.Update([file], Mark);
        Write("Kopie");
        Assert.ThrowsException<IOException>(() => library.Update([file], _ => PhotoLabels.Empty));
        Assert.ThrowsExactly<OperationCanceledException>(() => library.Locate(At("."), Filter, new(true)));
        Assert.IsTrue(Open().Get(file).Favorite);
    }
}
