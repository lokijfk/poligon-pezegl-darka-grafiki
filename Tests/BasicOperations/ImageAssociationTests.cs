using Microsoft.Win32;

namespace BasicOperations;

[TestClass]
public sealed class ImageAssociationTests : TemporaryFolder
{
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
