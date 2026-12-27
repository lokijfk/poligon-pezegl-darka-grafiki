using System.Text.Json;
using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;

namespace BasicOperations;

[TestClass]
public sealed class LibraryTests : TemporaryFolder
{
    private PhotoLibrary Open() => new(At("biblioteka.json"));

    [TestMethod]
    public void RatingsAndTagsSurviveReopeningAndChangesFromAnotherWindow()
    {
        var file = Write("Łódź.jpg");
        var first = Open();
        var second = Open();
        first.Update([file], p => p with { Favorite = true, Rating = 5 });
        second.Update([file], p => p with { Tags = ["Podróże", "Łódź"] });
        var saved = Open().Get(file.ToUpperInvariant());
        Assert.IsTrue(saved.Favorite);
        Assert.AreEqual(5, saved.Rating);
        CollectionAssert.AreEqual(new[] { "Podróże", "Łódź" }, saved.Tags);
        Assert.AreEqual("oryginał", File.ReadAllText(file));
    }

    [TestMethod]
    public void AlbumChangesNeverDeleteFilesOrOtherAssignments()
    {
        var a = Write("a.jpg");
        var b = Write("b.jpg");
        var library = Open();
        library.EditAlbum(null, "Pusty");
        library.Update([a, b], p => p with { Albums = ["Lato", "Rodzina"] });
        library.EditAlbum("Lato", "Urlop");
        Assert.ThrowsExactly<ArgumentException>(() => library.EditAlbum("Urlop", "RODZINA"));
        library.EditAlbum("Rodzina", null);
        var saved = Open();
        CollectionAssert.AreEquivalent(new[] { "Urlop", "Pusty" }, saved.Albums.ToArray());
        CollectionAssert.AreEqual(new[] { "Urlop" }, saved.Get(a).Albums);
        CollectionAssert.AreEqual(new[] { "Urlop" }, saved.Get(b).Albums);
        Assert.IsTrue(File.Exists(a) && File.Exists(b));
    }

    [TestMethod]
    public void RelocationHandlesFileAndFolderBoundaries()
    {
        var library = Open();
        string album = Folder("kot");
        string other = Folder("koty");
        string original = Write(Path.Combine("kot", "a.png"));
        string untouched = Write(Path.Combine("koty", "a.png"));
        library.Update([original, untouched], p => p with { Rating = 4 });
        string renamed = SafeFiles.Rename(original, "b.png", false);
        library.Relocate([(original, renamed)]);
        string target = SafeFiles.Rename(album, "nowy", true);
        library.Relocate([(album, target)], true);
        Assert.AreEqual(4, Open().Get(Path.Combine(target, "b.png")).Rating);
        Assert.IsTrue(Open().Get(original).IsEmpty && Open().Get(renamed).IsEmpty);
        Assert.AreEqual(4, Open().Get(Path.Combine(other, "a.png")).Rating);
        library.Relocate([(target, null)], true);
        Assert.AreEqual(1, Open().Select(p => p.Rating == 4).Length);
    }

    [TestMethod]
    public void BrokenLibraryIsNeverOverwritten()
    {
        var file = Write("biblioteka.json", "{uszkodzony");
        var library = Open();
        Assert.IsNotNull(library.Error);
        Assert.ThrowsExactly<JsonException>(() => library.Update([At("test.png")], p => p with { Rating = 2 }));
        Assert.AreEqual("{uszkodzony", File.ReadAllText(file));
    }

    [TestMethod]
    public void VirtualSelectionHonorsExclusionsAndMissingFiles()
    {
        var file = Write("a.png");
        var hidden = Write("b.png");
        var directory = Folder("prywatny");
        var privatePhoto = Write(Path.Combine("prywatny", "c.png"));
        var result = PhotoSearch.Find("", new BrowsingFilter([".png"], [directory], [hidden]), new(),
            "Nazwa", "Rosnąco", default, [file, hidden, privatePhoto, At("brak.png")]);
        Assert.AreEqual(file, result.Files.Single().FullName);
        Assert.AreEqual(1, result.Skipped);
    }

    private sealed class Reject : IDialogService
    {
        public DialogChoice Show(DialogViewModel model) => DialogChoice.Cancel;
    }

    [TestMethod]
    public void BulkEditingPreservesOtherTagsAndCanClearRatings()
    {
        using var a = new Photo(Write("a.jpg"));
        using var b = new Photo(Write("b.jpg"));
        var store = Open();
        store.Update([a.Path], p => p with { Tags = ["Rodzina"] });
        var model = new LibraryViewModel(store, new GalleryViewModel(), () => [a, b], () => { }, new Reject());
        model.Tag = "Morze";
        model.MarkCommand.Execute("tag+");
        model.Tag = "morze";
        model.MarkCommand.Execute("tag+");
        model.MarkCommand.Execute("5");
        Assert.AreEqual(5, store.Get(a.Path).Rating);
        Assert.AreEqual(5, store.Get(b.Path).Rating);
        Assert.AreEqual(2, store.Get(a.Path).Tags.Length);
        model.MarkCommand.Execute("0");
        model.MarkCommand.Execute("tag-");
        CollectionAssert.AreEqual(new[] { "Rodzina" }, store.Get(a.Path).Tags);
        Assert.IsTrue(store.Get(b.Path).IsEmpty);
        model.Album = "Album";
        model.ManageCommand.Execute("create");
        model.ManageCommand.Execute("delete");
        Assert.IsTrue(Open().Albums.Contains("Album"));
    }
}
