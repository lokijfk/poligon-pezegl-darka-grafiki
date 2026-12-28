using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class LegacyInstallationTests : TemporaryFolder
{
    [TestMethod]
    public void MergeKeepsNewPreferencesAndBacksUpIni()
    {
        string old = Write("V1.ini", "[Folders]\nPathFolderTree=C:\\A;D:\\B\n[General]\nExtension=.jpg,.bmp\nVersion=1.0\n" +
            "[Interface]\nSwitchToggleButton=True\nVisibleToolBar=False\nWheelChangesPhoto=False\n[Sortowanie]\nSortowaniekryterium=Data\n");
        string path = Write("V2.ini", "[Folders]\nPathFolderTree=C:\\a;D:\\C\n[General]\nExtension=.jpg,.gif\nVersion=2.2\n" +
            "[Interface]\nSwitchToggleButton=False\nWheelChangesPhoto=True\n");
        byte[] before = File.ReadAllBytes(path);
        string backup = LegacyInstallation.Import(old, new IniFile(path));
        CollectionAssert.AreEqual(before, File.ReadAllBytes(Path.Combine(backup, "V2.ini")));
        var ini = new IniFile(path);
        Assert.AreEqual(@"C:\a;D:\C;D:\B", ini.GetValue("Folders", "PathFolderTree"));
        Assert.AreEqual(".jpg,.gif,.bmp", ini.GetValue("General", "Extension"));
        Assert.AreEqual("2.2", ini.GetValue("General", "Version"));
        Assert.AreEqual("Data", ini.GetValue("Sortowanie", "Sortowaniekryterium"));
        Assert.IsTrue(ini.GetBoolValue("Interface", "WheelChangesPhoto"));
        Assert.IsTrue(ini.GetBoolValue("Interface", "SwitchToggleButton"));
    }

    [TestMethod]
    public void RemoveOnlyVerifiedLinksAndEntriesAndRecoverFromFailure()
    {
        string key = @"Software\PoligonV1Test-" + Guid.NewGuid().ToString("N");
        try
        {
            using var user = Registry.CurrentUser.CreateSubKey(key);
            string folder = Folder("V1");
            string desktop = Folder("Desktop");
            string exe = Write(Path.Combine("V1", LegacyInstallation.Name + ".exe"));
            string ini = Write("V1/" + LegacyInstallation.Name + ".ini");
            string photo = Write("V1/user.png");
            string v2 = Write("V2.exe");
            string link = At("Desktop/Poligon PG.lnk");
            string other = At("Desktop/V2.lnk");
            Shortcut.Create(link, exe, "", folder, "", "", "");
            Shortcut.Create(other, v2, "", folder, "", "", "");
            string handler = LegacyAssociations.Handler + @"\shell\open\command";
            string open = LegacyAssociations.Explorer + @"\.png\OpenWithList";
            string choice = LegacyAssociations.Explorer + @"\.png\UserChoiceLatest\ProgId";
            void Set(string path, string name, string value)
            {
                using var sub = user.CreateSubKey(path);
                sub.SetValue(name, value);
            }
            string? Get(string path, string name)
            {
                using var sub = user.OpenSubKey(path);
                return sub?.GetValue(name) as string;
            }
            Set(open, "a", Path.GetFileName(exe));
            Set(open, "b", "V2.exe");
            Set(open, "MRUList", "ba");
            Set(choice, "ProgId", LegacyAssociations.App);
            Set(handler, "", $"\"{exe}\" \"%1\"");
            string Remove(Action<string> recycle) => LegacyInstallation.RemoveFiles(folder, desktop, At("backup"), user, recycle);
            StringAssert.Contains(Assert.ThrowsException<InvalidOperationException>(() => Remove(_ => Assert.Fail())).Message, ".png");
            Assert.IsTrue(File.Exists(exe));
            Set(choice, "ProgId", ImageAssociations.Id);
            Set(handler, "", $"\"{v2}\" \"%1\"");
            Assert.ThrowsException<InvalidOperationException>(() => Remove(_ => Assert.Fail()));
            Set(handler, "", $"\"{exe}\" \"%1\"");
            try { Remove(_ => throw new IOException("test")); Assert.Fail(); }
            catch (IOException ex) { Assert.AreEqual("test", ex.Message); }
            Assert.AreEqual("ba", Get(open, "MRUList"));
            Assert.AreEqual(Path.GetFileName(exe), Get(open, "a"));
            Assert.IsTrue(File.Exists(link) && File.Exists(ini) && File.Exists(exe));
            string backup = Remove(staged => Directory.Move(staged, At("kosz")));
            Assert.IsTrue(File.Exists(Path.Combine(backup, Path.GetFileName(ini))));
            Assert.IsTrue(File.Exists(Path.Combine(backup, "associations.json")));
            Assert.IsFalse(File.Exists(exe) || File.Exists(link) || File.Exists(ini));
            Assert.IsTrue(File.Exists(photo) && File.Exists(other) && File.Exists(v2));
            Assert.IsNull(Get(handler, ""));
            Assert.IsNull(Get(open, "a"));
            Assert.AreEqual("b", Get(open, "MRUList"));
            Assert.AreEqual("V2.exe", Get(open, "b"));
            Assert.AreEqual(ImageAssociations.Id, Get(choice, "ProgId"));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(key, false); }
    }
}
