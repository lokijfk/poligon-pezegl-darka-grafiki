using Microsoft.Win32;

using poligon_pezeglądarka_grafiki.ViewModel;

namespace BasicOperations;

[TestClass]
public sealed class ImageAssociationTests : TemporaryFolder
{
    [TestMethod]
    public async Task ShellOverridesStaleRegistryAndRefreshPreservesEdits()
    {
        string path = @"Software\PoligonTest-" + Guid.NewGuid().ToString("N");
        try
        {
            using var root = Registry.CurrentUser.CreateSubKey(path);
            using var classes = root.CreateSubKey(@"Software\Classes");
            using var choice = root.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\UserChoice");
            choice.SetValue("ProgId", "StaleApp");
            string exe = Write("Poligon test.exe");
            var current = new ImageAssociations.DefaultApp("Real.Photo", "Real Photo", null);
            var source = new ImageAssociations(root, classes, ext => ext == ".jpg" ? current : new(null, null, null));
            source.Apply(new HashSet<string> { ".jpg" }, exe);
            string? uri = null;
            var panel = new AssociationsViewModel(source, value => uri = value);
            await panel.LoadAsync();
            AssociationRow Row(string extension) => panel.Rows.Single(r => r.Extension == extension);
            Assert.AreEqual("Real Photo", Row(".jpg").ApplicationName);
            Assert.IsFalse(Row(".jpg").IsDefault);
            Assert.IsTrue(panel.CanOpen);
            panel.OpenDefaultsCommand.Execute(null);
            Assert.AreEqual(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
                ? "ms-settings:defaultapps?registeredAppUser=Poligon%20Grafika%20V2" : "ms-settings:defaultapps", uri);
            Row(".png").Selected = true;
            current = new(ImageAssociations.Id, "Poligon", exe);
            await panel.LoadAsync();
            Assert.IsTrue(Row(".jpg").IsDefault);
            Assert.IsTrue(Row(".png").Selected);
            Assert.IsFalse(Row(".png").Registered);
            Assert.IsFalse(panel.CanOpen);
            await panel.RefreshCommand.ExecuteAsync(null);
            Assert.IsFalse(Row(".png").Selected);
            CollectionAssert.AreEqual(new[] { ".jpg" }, source.Apply(new HashSet<string>(), exe));
            Assert.AreEqual("StaleApp", choice.GetValue("ProgId"));
            Assert.AreEqual("Real.Photo", source.List().Single(r => r.Extension == ".jpg").Previous);
            current = new(@"Applications\Poligon test.exe", "Poligon", exe);
            CollectionAssert.AreEqual(new[] { ".jpg" }, source.Apply(new HashSet<string>(), exe));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
    }

    [TestMethod]
    public void RegisterOneAllAndNoneWithoutLosingPreviousChoice()
    {
        string path = @"Software\PoligonTest-" + Guid.NewGuid().ToString("N");
        try
        {
            using var root = Registry.CurrentUser.CreateSubKey(path, true);
            using var classes = root.CreateSubKey(@"Software\Classes");
            using var choice = root.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\UserChoice");
            choice.SetValue("ProgId", "Old.Editor");
            using var others = classes.CreateSubKey(@".jpg\OpenWithProgids");
            others.SetValue("Other", "untouched");
            var service = new ImageAssociations(root, classes);
            string exe = Write("program test.exe");
            service.Apply(new HashSet<string> { ".jpg" }, exe);
            Assert.AreEqual(".jpg", service.List().Single(x => x.Enabled).Extension);
            Assert.AreEqual("Old.Editor", choice.GetValue("ProgId"));
            using var command = classes.OpenSubKey(ImageAssociations.Id + @"\shell\open\command");
            Assert.AreEqual($"\"{exe}\" \"%1\"", command!.GetValue(""));
            using var latest = root.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\UserChoiceLatest\ProgId");
            latest.SetValue("ProgId", ImageAssociations.Id);
            Assert.AreEqual(ImageAssociations.Id, service.List().Single(x => x.Enabled).Current);
            service.Apply(ImageAssociations.Extensions.ToHashSet(), exe);
            Assert.IsTrue(service.List().All(x => x.Enabled));
            CollectionAssert.AreEqual(new[] { ".jpg" }, service.Apply(new HashSet<string>(), exe));
            Assert.AreEqual("Old.Editor", service.List().Single(x => x.Enabled).Previous);
            latest.SetValue("ProgId", "Other.Editor");
            service.Apply(new HashSet<string>(), exe);
            Assert.AreEqual("Other.Editor", latest.GetValue("ProgId"));
            Assert.AreEqual("Old.Editor", choice.GetValue("ProgId"));
            Assert.IsFalse(service.List().Any(x => x.Enabled));
            Assert.AreEqual("Old.Editor", service.List().Single(x => x.Extension == ".jpg").Previous);
            Assert.AreEqual("untouched", others.GetValue("Other"));
            Assert.IsNull(others.GetValue(ImageAssociations.Id));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
    }
}
