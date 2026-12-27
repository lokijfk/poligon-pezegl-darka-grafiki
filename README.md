# poligon przeglądarka grafiki V2

Od wersji V2 program jest pisany przy użyciu Codex.

<p>"Poligon to wydzielony teren do ćwiczeń wojskowych, testów i eksperymentów, ale słowo to ma też znaczenie geometryczne (wielokąt) oraz używane jest potocznie w innych kontekstach, np. jako obszar do prób czy badawczy, a także jako nazwa czasopisma czy skały wspinaczkowej. W terminologii wojskowej oznacza obszar do szkolenia strzeleckiego, taktycznego i innych, w tym np. użycia broni jądrowej."</p>
<p>To jest mój własny poligon, tu testuję rozwiązania i ćwiczę moje umiejętności.</p>

## do tej pory zrobione	
	* widok galerii
	* widok pełnoekranowy - oprócz przeglądu pełnoekranowego, powiększanie i pomniejszanie przeglądanego obrazu
	* panel ustawień i powitalny (pomocy)
	* zapis/odczyt ustawień do pliku ini - plik ustawień domyślnych
	* interakcje między widokami - kopiowanie, przenoszenie, drag&drop,usuwanie do kosza i permanentne

## Testy automatyczne

Do uruchomienia testów potrzebny jest Windows z SDK .NET obsługującym
`net9.0-windows` i środowiskiem .NET Desktop Runtime 9. Przy pierwszym
uruchomieniu NuGet pobierze brakujące pakiety.

W PowerShellu w katalogu rozwiązania uruchom cały zestaw jednym poleceniem.

```powershell
.\Tests\Run-Tests.ps1
```

Skrypt kończy pracę przy pierwszym nieudanym zestawie. Parametr
`-Configuration Release` wybiera kompilację Release, a `-SkipGallery`
pomija test otwierający okno WPF. Po przywróceniu pakietów można użyć
`-NoRestore`. Dane testowe powstają w katalogach tymczasowych.

| Zestaw | Zakres |
|---|---|
| BasicOperations | Pliki, foldery, obrazy, INI, filtrowanie, sortowanie i aktualizacje |
| FileSafety | Scenariusze zapisu, blokad, kolizji i odzyskiwania poprzedniej instalacji |
| GallerySmoke | Okno WPF, przewijanie, anulowanie ładowania i pamięć miniatur |

W Visual Studio otwórz **Test → Eksplorator testów**, żeby uruchomić
pojedyncze przypadki MSTest z projektu **BasicOperations**. Ten sam
zestaw uruchomisz z katalogu rozwiązania poleceniem `dotnet test -m:1`.

Pomiar wydajności z 10 000 plików JPEG jest osobnym testem. Potrzebuje
około 4 GiB wolnego miejsca w katalogu tymczasowym.

```powershell
$env:POLIGON_BENCHMARK = '10000'
try {
    dotnet run --project Tests/GallerySmoke/GallerySmoke.csproj -c Release
} finally {
    Remove-Item Env:POLIGON_BENCHMARK
}
```
	
	
