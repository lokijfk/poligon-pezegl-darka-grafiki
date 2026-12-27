using System.Collections;
using System.Diagnostics;
using System.IO;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Przechowuje sekcje i klucze pliku INI oraz obsługuje ich zapis.</summary>
internal class IniFile //: IDisposable
{
   
    #region ToDo
    /*
     * ToDo
     * 
     * kod do poprawy  i prepisać, wprowadzić linq
     * 
     * 
     * zmiana nazewnictwa Add, Remove, count, Contains, GetValue, GetKeys, GetSections,write (do zapisu na plik), Load i read, save
     * -zrobione-ifExist - tu sekcja lub klucz
     * -zrobione-dodać findSection i findkey - ma zwracać faktyczną nazwę klucza, chodzi o pominięcie wielkości liter
     * get - tu klucz bez sekcji - przeszukuje wszystkie sekcje podaje pierwszy znaleziony
     * get - klucz + sekcja
     * set -  jak wyżej
     * osobny write, ma zapisać strukturę do pliku o ile nie była zapisana
     * odczyt i zapis komentarzy, to może każdy jako jako osobna sekcja kub klucz w sekcji
     * odczyt pliku bez sekcji
     * odczyt pliku zaczynającego się bez sekcji a dalej są sekcje
     * czy da się zrobić sekcje specjalne zaczynające się od _-lub*
     * - ? sekcje specjalne będzie trzeba usuwać w metodzie zwracającej sekcje
     * - ? dorobić metodę prywatną zwracającą wszystkie sekcje
     * odczyt i zapis pustych wierszy - EMPTY
     * czy da sę zrobić konwertowanie stringów do np.: liczb od ręki 
     * tak żeby tego nie robić po pobraniu danych ?
     * dodać przechowywanie w kluczu tablicy lub listy, docelowo ma być zapisana jako stringi oddzielone przecinkami
     * lub jako wcześniej zdefiniowany obiekt, ale do tego potrzebna jest jakaś funkcja ładująca lub obiekt narzędziowy
     * to pozostaje kwestja jak to zrobić i podłączać pod klasę 
     */
    #endregion

    //public bool Transaction { get; set; }
    /// <summary>Blokuje automatyczny zapis zmian na dysku.</summary>
    public bool ReadOnly { get; set; }
    /// <summary>Flaga zarezerwowana dla ograniczeń edycji konfiguracji.</summary>
    public bool Restriction { get; set; }
    /// <summary>Ścieżka bieżącego pliku konfiguracyjnego.</summary>
    public string IniPath { get { return iniPath; } }

    #region ptivate
    /// <summary>Lokalizacja pliku używana przy odczycie i zapisie.</summary>
    private string iniPath;
    //ma określać czy klucze i sekcje będą sprawdzane dokładnie czy też wpisywane tak jak je pamięta wprowadzający
    //private bool restriction = false;
    // ta konstrukcja w przybliżeniu odzwierciedla wygląd pliku ini
    /// <summary>Słowniki wartości pogrupowane według sekcji.</summary>
    private readonly Dictionary<string, Dictionary<string, string>> ListAdw = [];

    /// <summary>Wczytuje sekcje i klucze, pomijając puste wiersze oraz komentarze.</summary>
    private bool LoadIni()
    {
        Debug.WriteLine("Load INI");
        string header = "", key, value, temp;
        int found;
        if (File.Exists(this.iniPath))
        {
            Debug.WriteLine("Load ini - znaleziono plik");
            foreach (string line in File.ReadLines(this.iniPath))
            {
                temp = line.Trim();
                if (temp.StartsWith(';') || temp.StartsWith('#') || (temp.Length == 0)) continue;
                if (temp.StartsWith('['))
                {
                    Debug.WriteLine("Load ini - znaleziono sekcję: " + temp);
                    found = temp.IndexOf("[");
                    header = temp[(found + 1)..].Remove(temp.IndexOf("]", found) - 1);
                    ListAdw[header] = [];
                }
                else
                {
                    Debug.WriteLine("Load ini - znaleziono parę klucz-wartość: " + temp);
                    found = temp.IndexOf("=");
                    key = temp.Remove(found);
                    value = temp[(found + 1)..];//temp.Substring(found + 1);                        
                    if (!header.Equals(""))
                        ListAdw[header][key] = value;
                }
            }
            return true;
        }
        else
        {
            Debug.WriteLine("Load ini - nie znaleziono pliku");
            string dir = iniPath.Substring(0, iniPath.LastIndexOf('\\'));
            //MessageBox.Show(dir);
            //tu zrobić inną obsługę katalogu, objekt powinien sięgać do pliku i nie przejmować sie katalogiem
            // co najwyżej utworzyć nowy plik w podanym katalogu o ile istnieje jak nie ma katalogu to 
            // powinien wywalić odpowiedni błąd
            _ = Directory.CreateDirectory(dir);
        }
        return false;
    }

    /// <summary>Czyści konfigurację w pamięci.</summary>
    private void ClearAll()
    {
        foreach (KeyValuePair<string, Dictionary<string, string>> item in ListAdw)
        {
            ListAdw[item.Key].Clear();
        }
        ListAdw.Clear();

        foreach (KeyValuePair<string, Dictionary<string, string>> item in ListAdw)
        {
            foreach (KeyValuePair<string, string> kvp in ListAdw[item.Key])
            {
                _ = ListAdw[item.Key].Remove(kvp.Key);
            }
            _ = ListAdw.Remove(item.Key);
        }
    }

    /// <summary>Tworzy wiersze pliku INI na podstawie zawartości sekcji.</summary>
    private string[] IniToArray()
    {
        if (ListAdw.Count > 0)
        {
            List<string> lista = [];
            foreach (KeyValuePair<string, Dictionary<string, string>> item in ListAdw)
            {
                lista.Add("[" + item.Key + "]");
                foreach (KeyValuePair<string, string> kvp in ListAdw[item.Key])
                {
                    lista.Add(kvp.Key + "=" + kvp.Value);
                }
            }
            return [.. lista];
        }
        return Array.Empty<string>();
    }

    #region Find private
    /// <summary>Wyszukuje nazwę sekcji, uwzględniając oryginalną pisownię.</summary>
    /// <param name="search">Szukana nazwa sekcji.</param>
    /// <param name="selector">Po nieudanym wyszukiwaniu zwraca nazwę wejściową zamiast pustego tekstu.</param>
    /// <returns>Nazwa sekcji z zachowaniem pisowni zapisanej w pliku lub wynik zastępczy.</returns>
    private string FindSection(string search, bool selector = false)
    {
        if (ExistsSection(search))
        {
            return search;
        }
        else
        {
            search = search.ToLower();
            var list = GetSectionList();
            foreach (var item in list)
            {
                if (item.ToLower().Equals(search))
                {
                    return item;
                }
            }

        }
        if (selector) return search;
        return string.Empty;
    }

    /// <summary>Wyszukuje klucz w podanej sekcji.</summary>
    private string FindKey(string search, string section, bool selector = false)
    {
        if (ExistsKey(search))
        {
            return search;
        }
        else
        {
            search = search.ToLower();
            //tu przydała by się lista wszystkch kluczy a nie tylko tych z sekcji!!
            var keys = GetKeysList(section);
            foreach (var key in keys)
            {
                if (key.ToLower().Equals(search))
                {
                    return key;
                }
            }
        }
        if (selector) return search;
        return string.Empty;
    }


    /// <summary>Szuka nazwy klucza w dostępnych sekcjach.</summary>
    private string FindKey(string search, bool selector = false)
    {
        if (ExistsKey(search))
        {
            return search;
        }
        else
        {
            search = search.ToLower();
            var keys = GetKeysList();
            foreach (var key in keys)
            {
                if (key.ToLower().Equals(search))
                {
                    return key;
                }
            }
        }
        if (selector) return search;
        return string.Empty;
    }

    #endregion find private


    #endregion private
    /// <summary>Sprawdza, czy istnieje sekcja lub klucz o podanej nazwie.</summary>
    public bool Exists(string search)
    {
        if (ExistsSection(search))
        {
            return true;
        }
        else if (ExistsKey(search))
        {
            return true;
        }
      
        return false;
    }
    /// <summary>Sprawdza obecność sekcji.</summary>
    public bool ExistsSection(string search)
    {
        if (ListAdw.ContainsKey(search))
        {
            return true;
        }
        return false;
    }
    /// <summary>Sprawdza obecność klucza w konfiguracji.</summary>
    public bool ExistsKey(string search)
    {
        var sekcje = GetSectionList();
        foreach (var sekcja in sekcje)
        {
            if (ListAdw[sekcja].ContainsKey(search))
            {
                return true;
            }
        }
        return false;
    }

    #region Get

    /// <summary>Wyszukuje sekcję zawierającą klucz.</summary>
    public string GetSectionKey(string search)
    {
        var sekcje = GetSectionList();
        foreach (var sekcja in sekcje)
        {
            if (ListAdw[sekcja].ContainsKey(search))
            {
                return sekcja;
            }
        }
        return string.Empty;
    }

    /// <summary>Zapisuje grupę zmian do pliku tymczasowego. Po udanej podmianie aktualizuje pamięć.</summary>
    internal void Update(Action<IniFile> change)
    {
        if (ReadOnly) throw new IOException(Txt.Get("Message.ConfigurationIsReadOnly"));
        var copy = new IniFile { ReadOnly = true };
        copy.ApplyDefaults(this);
        change(copy);
        SafeFiles.Write(iniPath, stream =>
        {
            using var writer = new StreamWriter(stream, leaveOpen: true);
            foreach (string line in copy.IniToArray()) writer.WriteLine(line);
        });
        ListAdw.Clear();
        ApplyDefaults(copy);
    }

    /// <summary>Uzupełnia brakujące ustawienia bez zastępowania wartości użytkownika.</summary>
    internal void ApplyDefaults(IniFile defaults)
    {
        foreach (var (section, values) in defaults.ListAdw)
        {
            if (!ListAdw.TryGetValue(section, out var current))
                ListAdw[section] = current = [];
            foreach (var (key, value) in values)
                current.TryAdd(key, value);
        }
    }

    /// <summary>Odczytuje wartość klucza z podanej sekcji.</summary>
    public string GetValue(string section, string key)
    {
        if (ListAdw.ContainsKey(section) && ListAdw[section].ContainsKey(key))
        {
            return ListAdw[section][key];
        }

        return string.Empty;
    }

    /// <summary>Zwraca ustawienie tekstowe.</summary>
    public string GetStringValue(string section, string key)
    {
        return GetValue(section, key);
    }

    /// <summary>Odczytuje ustawienie jako liczbę całkowitą.</summary>
    public int GetIniValue(string section, string key)
    {
        string x = GetValue(section, key);
        if ((x == null) || (x == string.Empty)) return -1;//throw new ArgumentNullException(Txt.Get("Message.ValueIsEmptyOrMissing"), nameof(key));

        return Convert.ToInt32(x);
    }

    /// <summary>Odczytuje ustawienie jako liczbę zmiennoprzecinkową.</summary>
    public double GetDoubleValue(string section, string key)
    {
        string x = GetValue(section, key);
        if ((x == null) || (x == string.Empty)) return 0;//throw new ArgumentNullException(Txt.Get("Message.ValueIsEmptyOrMissing"), nameof(key));

        //return Convert.ToInt32(x);
        //return Double.Parse(x);
        return Convert.ToDouble(x);
    }

    /// <summary>Wyszukuje wartość według klucza bez podania sekcji.</summary>
    public string GetValue(string key)
    {
        string section;
        if (ExistsKey(key))
        {
            section = GetSectionKey(key);
            return GetValue(section, key);
        }
        return "";
    }

    /// <summary>Odczytuje ustawienie logiczne, przyjmując fałsz dla pustej wartości.</summary>
    public bool GetBoolValue(string section, string key)
    {
        string x = GetValue(section, key);
        //if(x == "true") return true;
        if ((x == "") || (x == string.Empty)) return false;
        return Convert.ToBoolean(x);
        //return Convert.ToInt32(x);
        //return true
    }


    /// <summary>Udostępnia słownik sekcji lub <see langword="null"/>, gdy sekcja nie istnieje.</summary>
    public Dictionary<string, string>? GetSection(string section)
    {
        if (ListAdw.ContainsKey(section))
        {
            return ListAdw[section];
        }
        return null;
    }


    /// <summary>Zwraca nazwy wszystkich sekcji.</summary>
    public string[] GetSectionList()
    {
        return [.. ListAdw.Keys];
        // return Array.Empty<string>();
    }

    /// <summary>Zwraca klucze wskazanej sekcji.</summary>
    public string[] GetKeysList(string Section)
    {
        return [.. ListAdw[Section].Keys];
    }

    /// <summary>Zbiera klucze ze wszystkich sekcji.</summary>
    public string[] GetKeysList()
    {
        var section = GetSectionList();
        var keys = new ArrayList();
        foreach (var sec in section)
        {
            _ = keys.Add(ListAdw[sec].Keys.ToArray());
        }
        if (keys.Count > 0) return (string[])keys.ToArray();
        return Array.Empty<string>();
    }

    #endregion Get



    //czy tu dodać parametr wywołania?? pominiemy wtedy saveAs
    /// <summary>Zapisuje konfigurację, jeśli nie jest włączony tryb tylko do odczytu.</summary>
    public void SaveIni()
    {
        if (!ReadOnly)
        {
            //tu zabezpieczenie żeby całkowicie nie usunąć danych ale czy potrzebne ??
            string[] tab = IniToArray();
            //if(tab.Length > 0)
            File.WriteAllLines(this.iniPath, tab);//tu wyrzuca błąd po zmianie nazwy projektu, powinien założyć nowwy katalog i nowy plik !!
        }
    }

    /// <summary>Zapisuje konfigurację pod podaną ścieżką i tworzy brakujący katalog.</summary>
    public void SaveAs(string path = "")
    {
        if(path == null || path == string.Empty) 
            throw new ArgumentNullException(Txt.Get("Message.PathIsEmptyOrMissing"), nameof(path));
            iniPath = path;
        
            //badanie czy ścieszka istnieje
            if(!File.Exists(path))
            {
                // katalog nie istnieje, trzeba go utworzyć
                if (Path.GetDirectoryName(path) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
            }

            //a gdzie tu zrobić sprawdzenie czy katalog istnieje i jeśli nie to go utworzyć??

            // i gdzie zwrot że nie udało się zapisać pliku, bo katalog nie istnieje
            SaveIni();
        
    }

    //---- initialize, open the file and load the ini if it exists
    /// <summary>Przygotowuje konfigurację dla wskazanego pliku.</summary>
    public IniFile(string path = "")
    {
        //Transaction = false;
        ReadOnly = false;
        iniPath = path;
        bool result = false;
        if ((this.iniPath != "") && (this.iniPath != String.Empty))
        {
            try
            {
                result = LoadIni();
            }
            catch (Exception ex)
            {
                //tu zrobić obsługę błędu
                throw new Exception(Txt.Get("Message.ErrorReadingIniFile") + ex.Message);
            }
            //result = LoadIni();// tu brakuje komunikatu zwrotnego!!
        }
    }

    //~IniFile() => Dispose();

    /// <summary>Wczytuje konfigurację z nowej ścieżki.</summary>
    public void LoadIni(String path)
    {
        bool result = false;
        if ((this.iniPath != "") && (this.iniPath != String.Empty))
        {
            ClearAll();
        }
        this.iniPath = path;
        //ListAdw.Clear();
        try
        {
            result = LoadIni();
        }
        catch (Exception ex)
        {
            //tu zrobić obsługę błędu
            throw new Exception(Txt.Get("Message.ErrorReadingIniFile") + ex.Message);
        } //finally { 
        //result = LoadIni();
    }

    //---- reading data from ini keys

    #region Set do Zmiany

    //dodać get i set jednoparametrowe

    /// <summary>Dodaje lub aktualizuje wartość. W trybie zapisu utrwala zmianę na dysku.</summary>
    public void SetValue(string section, string key, string value)
    {
        if (ListAdw.ContainsKey(section))
        {
            if (ListAdw[section].ContainsKey(key))
            {
                ListAdw[section][key] = value;
            }
            else
            {
                ListAdw[section].Add(key, value);
            }
        }
        else
        {
            ListAdw[section] = new Dictionary<string, string>
            {
                { key, value }

            };
        }
        //to do poprawy a na pewno do zmiany
        if (!ReadOnly) SaveIni();
    }
    /* ToDo - ma zmieniać wartość istniejącego klucza, jak klucza nie ma to rzuca wyjątek
    public void SetValue(string key, string value)
    {

    //tu zobaczyć jak ma wyglądać rzucanie wyjątków


    }
    */
    #endregion Set do zmiany


    /// <summary>Przypisuje sekcji cały przekazany słownik.</summary>
    public void WriteAppendAll(string section, Dictionary<string, string> KeyVal)
    {
        if (ListAdw.ContainsKey(section))
        {
            ListAdw[section].Clear();
        }
        ListAdw[section] = KeyVal;
        //to do poprawy a na pewno do zmiany
        SaveIni();
    }

    /// <summary>Wprowadza przekazane pary kluczy i wartości do sekcji.</summary>
    public void Write(string section, Dictionary<string, string> KeyVal)
    {
        if (!ListAdw.ContainsKey(section))
        {
            ListAdw[section] = [];
        }
        foreach (KeyValuePair<string, string> kvp in KeyVal)
        {
            //lista.Add(kvp.Key + "=" + kvp.Value);
            ListAdw[section][kvp.Key] = kvp.Value;
        }
        //to do poprawy a na pewno do zmiany
        SaveIni();
    }

    //---- Remove (delete) keys and section

    /// <summary>Usuwa wskazaną sekcję.</summary>
    public void Remove(string section)
    {
        if (ListAdw.ContainsKey(section))
        {
            _ = ListAdw.Remove(section);
            SaveIni();
        }
    }

    /// <summary>Usuwa klucz z podanej sekcji.</summary>
    public void Remove(string section, string key)
    {
        if (ListAdw.ContainsKey(section) && ListAdw[section].ContainsKey(key))
        {
            _ = ListAdw[section].Remove(key);
            SaveIni();
        }
    }

    //---- tools

    //public void Dispose()
    //{
    //    SaveIni();

    //    ((IDisposable)ListAdw).Dispose();

    //    // throw new NotImplementedException();
    //}
}
