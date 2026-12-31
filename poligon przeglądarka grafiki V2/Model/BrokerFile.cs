using Microsoft.VisualBasic.FileIO;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;



namespace poligon_pezeglądarka_grafiki.Model;

// zmienić na PathHelper
/// <summary>Udostępnia ścieżki programu i operacje na plikach obrazów.</summary>
internal class BrokerFile
{
    //private static ModelPB model = null;
    /// <summary>Katalog danych programu w profilu użytkownika.</summary>
    public static string GetUserAppDataPath =>

        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "\\" +
            GetProjectName;

    /// <summary>Nazwa zestawu używana do budowy nazw plików programu.</summary>
    public static string GetProjectName
        => Assembly.GetExecutingAssembly().GetName().Name ?? throw new InvalidOperationException(Txt.Get("Message.MissingApplicationName"));

    /// <summary>Zwraca ścieżki pasujących plików w wybranej kolejności.</summary>
    public static string[] GetFiles(string folder, string kryterium, string kierunek, string[] patternArray)
    {
        string[] files = [];
        if (kierunek == "Rosnąco")
        {
            if (kryterium == "Nazwa")
            {
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower())).OrderBy(f => new FileInfo(f).Name).ToArray();
            }
            else if (kryterium == "Data")
            {
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderBy(f => new FileInfo(f).CreationTime).ToArray();//Select(static fn => new FileInfo(fn)).OrderBy(f => f.CreationTime);
            }
            else if (kryterium == "Wielkość")
            {
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderBy(f => new FileInfo(f).Length).ToArray();
            }
        }
        else
        {
            if (kryterium == "Nazwa")
            {
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderByDescending(f => new FileInfo(f).Name).ToArray();
            }
            else if (kryterium == "Data")
            {
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderByDescending(f => new FileInfo(f).CreationTime).ToArray();//Select(static fn => new FileInfo(fn)).OrderBy(f => f.CreationTime);
            }
            else if (kryterium == "Wielkość")
            {
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderByDescending(f => new FileInfo(f).Length).ToArray();
            }
            //return files = Directory.GetFiles(folder).OrderByDescending(f => new FileInfo(f).Name).ToArray();//OrderByDescending(f => f.Name);
        }
        return files;
    }

    /// <summary>Udostępnia sekwencję plików po filtrowaniu i sortowaniu.</summary>
    public static IEnumerable<string> IGetFiles(string folder, string kryterium, string kierunek, string[] patternArray)
    {
        //może zrobić lustrzaną metodę ale jako astnc task<IEnumerable<string>> żeby nie blokować wątku UI przy dużych katalogach??
        //string[] files = [];
        if (kierunek == "Rosnąco")
        {
            if (kryterium == "Nazwa")
            {
                /*
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(
                    new FileInfo(f).Extension.ToLower())).OrderBy(f => new FileInfo(f).Name).ToArray();
                */
                return Directory.EnumerateFiles(folder).Where(f => patternArray.Contains(
                    new FileInfo(f).Extension.ToLower())).OrderBy(f => new FileInfo(f).Name);
                /*
                return files = Directory.GetFiles(folder).Where(f => patternArray.Contains(
                    new FileInfo(f).Extension.ToLower())).OrderBy(f => new FileInfo(f).Name).ToArray();*/
            }
            else if (kryterium == "Data")
            {
                return Directory.EnumerateFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderBy(f => new FileInfo(f).CreationTime);
            }
            else if (kryterium == "Wielkość")
            {
                return Directory.EnumerateFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderBy(f => new FileInfo(f).Length);
            }
        }
        else
        {
            if (kryterium == "Nazwa")
            {
                return Directory.EnumerateFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderByDescending(f => new FileInfo(f).Name);
            }
            else if (kryterium == "Data")
            {
                return Directory.EnumerateFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderByDescending(f => new FileInfo(f).CreationTime);
            }
            else if (kryterium == "Wielkość")
            {
                return Directory.EnumerateFiles(folder).Where(f => patternArray.Contains(new FileInfo(f).Extension.ToLower()))
                    .OrderByDescending(f => new FileInfo(f).Length);
            }
            
        }
        return Directory.EnumerateFiles(folder);
    }

    /// <summary>Odczytuje metadane i sortuje cały katalog przed podziałem galerii na strony.</summary>
    /// <param name="folder">Ścieżka katalogu źródłowego.</param>
    /// <param name="sort">Kryterium sortowania zdjęć.</param>
    /// <param name="direction">Kierunek sortowania zdjęć.</param>
    /// <param name="extensions">Rozszerzenia z kropką, porównywane bez rozróżniania wielkości liter.</param>
    /// <param name="token">Token anulowania bieżącej operacji.</param>
    /// <returns>Metadane wszystkich pasujących plików w kolejności wyświetlania.</returns>
    public static Task<FileInfo[]> ReadGalleryAsync(string folder, string sort, string direction,
        string[] extensions, CancellationToken token) =>
        ReadGalleryAsync(folder, sort, direction, new BrowsingFilter(extensions), token);

    /// <summary>Odczytuje zdjęcia z uwzględnieniem wykluczeń katalogów i pojedynczych plików.</summary>
    internal static Task<FileInfo[]> ReadGalleryAsync(string folder, string sort, string direction,
        BrowsingFilter filter, CancellationToken token) => Task.Run(() =>
    {
        if (!filter.AllowsFolder(folder)) return Array.Empty<FileInfo>();
        var files = new List<FileInfo>();
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles())
        {
            token.ThrowIfCancellationRequested();
            if (filter.AllowsFile(file.FullName)) files.Add(file);
        }

        return SortGallery(files, sort, direction, token);
    }, token);

    /// <summary>Sortuje całą listę wyników przed podziałem na strony galerii.</summary>
    internal static FileInfo[] SortGallery(List<FileInfo> files, string sort, string direction, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        bool descending = direction == "Malejąco";
        IOrderedEnumerable<FileInfo> Order<TKey>(Func<FileInfo, TKey> key) =>
            descending ? files.OrderByDescending(key) : files.OrderBy(key);

        var sorted = sort switch
        {
            "Format" => Order(f => f.Extension),
            "Data" => Order(f => f.LastWriteTime),
            "Wielkość" => Order(f => f.Length),
            _ => Order(f => f.Name)
        };
        token.ThrowIfCancellationRequested();
        return sorted.ThenBy(f => f.Name).ThenBy(f => f.FullName).ToArray();
    }

    /// <summary>Wybiera pierwszy pasujący plik z listy uporządkowanej według daty.</summary>
    public static string GetNewFile(string folder, string[] patternArray)
    {
        return BrokerFile.GetFiles(folder, "Data", "", patternArray).First();
        //return string.Empty;
    }

    //public static string[] GetFiles(string folder, string kryterium, string kierunek)
    //{
    //    //trzeba wymyśleć jak to ma być zrobione żeby brał to z jakiejś zmiennej globalnej
    //    string[] patternArray = [".jpg", ".jpeg",".bmp",".png",".webp"];
    //    return GetFiles(folder, kryterium, kierunek, patternArray);
        
    //}

    /// <summary>Odrzuca katalogi brakujące, ukryte i wybrane katalogi systemowe.</summary>
    public static bool AtrDir(string pathx)
    {
        if (string.IsNullOrEmpty(pathx) || !Directory.Exists(pathx)) return false;
        bool ret = true;
        try
        {
            DirectoryInfo di = new(pathx);
            FileAttributes attributes = File.GetAttributes(pathx);
            if ((attributes & FileAttributes.Hidden) == FileAttributes.Hidden)
            {
                ret = false;
            }
            if ((di.Name.Equals("RECYCLE")) || (di.Name.Equals("System Volume Information")))
            {
                ret = false;
            }
        }
        catch { return false; }
        return ret;
    }

    /// <summary>Sprawdza reguły dostępu do katalogu dla wbudowanej grupy użytkowników.</summary>
    public static bool AccessDirectory(string path)
    {
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return false;
        try
        {

            DirectoryInfo di = new(path);
            DirectorySecurity security = di.GetAccessControl(AccessControlSections.Access);
            SecurityIdentifier users = new(WellKnownSidType.BuiltinUsersSid, null);
            /*Debug.WriteLine("-- jest: " + path
                + " security "+ security + " users "+ users

                );*/
            foreach (AuthorizationRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            {
                /*Debug.WriteLine("-- jest w foreach - rule.IdentityReference: "+ rule.IdentityReference
                    +" users: "+ users
                    );*/
                if (rule.IdentityReference == users)
                {
                    Debug.WriteLine("-- jestw if");
                    FileSystemAccessRule rights = ((FileSystemAccessRule)rule);
                    if (rights.AccessControlType == AccessControlType.Allow)
                    {
                        Debug.WriteLine("-- jestw if Allow");
                        if ((FileSystemRights.Modify == (rights.FileSystemRights & FileSystemRights.Modify))
                            || (FileSystemRights.ReadAndExecute == (rights.FileSystemRights & FileSystemRights.ReadAndExecute))
                            )
                            return true;
                    }
                }
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    #region kalkulacj MD5 i double to string z przeliczeniem na KB,MG i GB
    /// <summary>Oblicza sumę MD5 tekstu.</summary>
    static public string CalculateMD5Sting(string input)
    {

        // Use input string to calculate MD5 hash
        using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
        {
            byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);
            byte[] hashBytes = md5.ComputeHash(inputBytes);

            return Convert.ToHexString(hashBytes); // .NET 5 +
        }
    }
    /// <summary>Oblicza sumę MD5 zawartości pliku.</summary>
    static public string CalculateMD5(string filename)
    {
        using (var md5 = MD5.Create())
        {
            using (var stream = File.OpenRead(filename))// tu sprawdzanie zrobić sprawdzanie czy do pliku jest dostęp jak nie ma to wyjątek
            {
                var hash = md5.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                //return Encoding.Default.GetString(md5.ComputeHash(stream));// tu wychodzą jakieś haszcze
                //return md5.ComputeHash(stream).ToString();
            }
        }
    }

    /// <summary>Formatuje rozmiar pliku do wyświetlenia.</summary>
    static public string Prdouble(double size)
    {
        double kb = 0.0;
        string og = string.Empty;
        if (size > 1000)
        {
            kb = size / 1024;
            og = " KB";
        }
        if (kb > 1000)
        {
            kb = kb / 1024;
            og = " MB";
        }
        if (kb > 1000)
        {
            kb = kb / 1024;
            og = " GB";
        }
        return kb.ToString("F2") + og;
        //return string.Empty;
    }

    #endregion 

    /// <summary>Przenosi plik do Kosza i sprawdza, czy zniknął ze ścieżki źródłowej.</summary>
    public static bool DeleteFile(string FileToDele)
    {
        //dodać sprawdzanie czy plik można usunąć
        //jak nie może usunąć to wyrzuca wyjątek, trzeba to obsłużyć?
        //dodąć wersję z pytaniem systemowym
        if (File.Exists(FileToDele))
        {
            try
            {
                FileSystem.DeleteFile(FileToDele, UIOption.OnlyErrorDialogs,
                    RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                return !File.Exists(FileToDele);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                return false;
            }
        }
        return false;
    }

    /// <summary>Usuwa plik trwale, bez użycia Kosza.</summary>
    public static bool DeleteFileStrong(string FileToDele)
    {
        try
        {
            File.Delete(FileToDele);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return false;
        }
        return true;
    }


    /// <summary>Przenosi katalog z zawartością do Kosza i zgłasza błąd, jeśli katalog pozostał na dysku.</summary>
    public static void DeleteDirectory(string path)
    {
        FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs,
            RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
        if (Directory.Exists(path)) throw new IOException(Txt.Get("Message.CouldNotDeleteFolder0", path));
    }

}
