# Poligon – przeglądarka grafiki V2

Poligon to przeglądarka i edytor zdjęć dla Windows x64. Pozwala przeglądać katalogi, porównywać zdjęcia, wyszukiwać podobne obrazy i organizować kolekcję za pomocą ocen, tagów oraz albumów. Od wersji V2 rozwijam program przy użyciu Codex.

**[Pobierz wersję 2.7.0 dla Windows x64](https://github.com/lokijfk/poligon-pezegl-darka-grafiki/releases/download/v2.7.0/Poligon-V2.7.0-win-x64.zip)** · [Opis wydania i suma kontrolna](https://github.com/lokijfk/poligon-pezegl-darka-grafiki/releases/tag/v2.7.0)

[Historia zmian](#historia-zmian) · [Instrukcja obsługi](#instrukcja-obsługi) · [Plan rozwoju](PLAN.md) · [Budowanie wydania](#budowanie-wydania)

> **Korzystasz z programu na własną odpowiedzialność.** Jako autor nie odpowiadam za straty ani uszkodzenia wynikające z korzystania z programu, w tym za utratę lub uszkodzenie plików. Przed edycją zdjęć i operacjami grupowymi zalecam wykonanie kopii zapasowej oryginałów.

## Wymagania i pierwsze uruchomienie

1. Na komputerze z 64-bitowym systemem Windows zainstaluj [Microsoft .NET Desktop Runtime 10 dla Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Wybierz **.NET Desktop Runtime**. Do uruchomienia gotowej aplikacji nie potrzebujesz SDK ani Visual Studio.
2. Otwórz [najnowsze wydanie na GitHubie](https://github.com/lokijfk/poligon-pezegl-darka-grafiki/releases/latest). W sekcji **Assets** pobierz plik o nazwie `Poligon-V…-win-x64.zip`. Archiwa **Source code** zawierają kod źródłowy.
3. Rozpakuj **cały ZIP** do osobnego katalogu, razem z bibliotekami oraz folderami `Config` i `Languages`. Uruchom `poligon przeglądarka grafiki V2.exe`.
4. Dodaj katalog ze zdjęciami do drzewa po lewej stronie. Skróty klawiaturowe znajdziesz na ekranie powitalnym.

Możesz korzystać z rozpakowanej aplikacji albo wybrać **Ustawienia → Instalacja
i aktualizacje → Zainstaluj w profilu**. Do aktualizacji zamknij zainstalowany
program i uruchom nowy pakiet spoza folderu instalacji. W ustawieniach wybierz
**Aktualizuj z katalogu**. Program zachowa pliki INI i kopię poprzedniego katalogu
obok instalacji. Biblioteka znajduje się w osobnym folderze.

W wersji 2.7.0 obsługa ZIP, RAR, 7Z i PDF jest wbudowana. Nie musisz instalować WinRAR, 7-Zip ani czytnika PDF. Informacje o opcjonalnych dekoderach znajdziesz w **Ustawienia → Formaty i dekodery**, a wykaz składników w **Ustawienia → O programie i licencjach**.

**Przy aktualizacji** ze starszych wersji program może poprosić o ponowne pobranie pełnej paczki, jeśli poprzedni aktualizator pominął biblioteki. Z wersji 2.1.2 lub starszej przejdź ręcznie, rozpakowując cały ZIP.

## Historia zmian

Poniższe zestawienie obejmuje również etapy rozwoju, które nie miały osobnej paczki na GitHubie.

| Wersja | Najważniejsze zmiany |
| --- | --- |
| **2.7.1 (w przygotowaniu)** | Drukowanie zdjęć i zaznaczonych fragmentów z podglądem oraz zapisem do PDF. |
| **2.7.0** | Podgląd ZIP, RAR, 7Z i PDF przez Ctrl+O. Konfigurowalna lista plików, zaznaczanie ramką, licznik i rozmiar zaznaczenia. Informacje o programie i licencjach. |
| **2.6.0** | Edycja EXIF i mapa offline. Poprawione kadrowanie oraz pasek narzędzi edytora. |
| **2.5.0** | Histogram, próbnik kolorów, filtry, tekst, znaki wodne, ramki i bezstratny obrót zgodnych plików JPEG. |
| **2.4.3** | Automatyczne odświeżanie katalogu z zachowaniem zaznaczenia i przewinięcia. |
| **2.4.2** | Historia katalogów, przyciski wstecz i dalej, powrót do ostatniego zdjęcia. |
| **2.4.1** | Mniejsze zużycie RAM i wybór pracy z bazą miniatur lub bez niej. |
| **2.4.0** | Dyskowa pamięć podręczna miniaturek w SQLite. |
| **2.3.2** | Grupy formatów, ikony plików i naprawa rejestracji skojarzeń. |
| **2.3.1** | Rejestracja formatów i wybór aplikacji domyślnej w Windows. |
| **2.3.0** | Nowe formaty obrazów, informacje o dekoderach, instalacja w profilu i migracja. |
| **2.2.2** | Poprawki przeciągania zdjęć i menu przypisywania do biblioteki. |
| **2.2.1** | Postęp, anulowanie i cofanie transferów, import ustawień z V1, TIFF i animowane GIF-y. |
| **2.2.0** | Edytowalne pliki językowe po polsku, angielsku, ukraińsku i japońsku. |
| **2.1.2** | Rozszerzany podgląd danych AI z PNG oraz zapis widoczności paneli EXIF i AI. |
| **2.1.1** | Poprawki aktualizacji starszych wersji i czytelniejsze komunikaty o błędach. |
| **2.1.0** | Aktualizacje z GitHuba, porównywanie i wyszukiwanie podobnych zdjęć, kopie biblioteki i odczyt danych AI. |
| **2.0.0** | Pierwsze stabilne wydanie V2 na .NET 10. Galeria, pełny ekran, edytor, wyszukiwanie, biblioteka i operacje grupowe. |

## Instrukcja obsługi

### Drukowanie od wersji 2.7.1

Zaznacz jedno zdjęcie w galerii lub otwórz je w edytorze i naciśnij **Ctrl+P**. W podglądzie wybierz format papieru (domyślnie A4), orientację, margines i skalę. Możesz zapisać stronę do PDF lub wybrać drukarkę.

W edytorze narysuj ramkę kadrowania bez zatwierdzania kadru. **Ctrl+P** pokaże zaznaczony fragment. Po wydruku przeciągnij wnętrze ramki i ponownie naciśnij **Ctrl+P**. Przytrzymaj **Shift**, aby zacząć nową ramkę wewnątrz poprzedniej. **Esc** usuwa zaznaczenie.

- [Lista i zaznaczanie](#lista-plików-i-zaznaczanie-miniatur) · [Archiwa i PDF](#archiwa-i-dokumenty-pdf) · [Pełny ekran](#podgląd-pełnoekranowy)
- [Edycja zdjęć](#edytor-obrazów) · [EXIF i dane AI](#właściwości-zdjęć-exif-i-dane-ai) · [Porównywanie](#porównywanie-dwóch-zdjęć)
- [Biblioteka](#biblioteka-zdjęć) · [Kopie biblioteki](#kopia-biblioteki-nie-zawiera-zdjęć) · [Wyszukiwanie](#wyszukiwanie-i-filtrowanie)
- [Język aplikacji](#język-aplikacji) · [Aktualizacje](#sprawdzanie-aktualizacji) · [Testy](#testy-automatyczne)

## Lista plików i zaznaczanie miniatur

Kliknij nagłówek kolumny, żeby posortować cały wynik. Kolejne kliknięcie odwraca kierunek.
Przeciągnij krawędź nagłówka, by zmienić szerokość. Przycisk po prawej stronie nagłówków
lub prawy przycisk myszy na nagłówku otwiera wybór kolumn. Program zapamiętuje układ w INI.
Wymiary są sortowane według liczby pikseli. Data wykonania pochodzi z EXIF.

W **Ustawienia → Wygląd** można wybrać ikony formatów zamiast miniatur na liście.
Program wczytuje wtedy cały bieżący katalog bez tworzenia podglądów. Włączenie kolumn
z wymiarami lub datą wykonania wymaga odczytu nagłówków widocznych zdjęć.
Sortowanie po tych danych wymaga sprawdzenia wszystkich plików w wyniku.

Na liście kliknij ponownie nazwę po krótkiej przerwie lub naciśnij **F2**, aby ją zmienić.
**Enter** zatwierdza, **Esc** anuluje, a dwuklik otwiera zdjęcie.
W galerii przeciągnij od pustego miejsca, aby zaznaczyć zdjęcia ramką. Przy górnej
i dolnej krawędzi galeria przewija się automatycznie. **Ctrl** dodaje do zaznaczenia,
**Esc** je przywraca. Stopka pokazuje liczbę wybranych plików i ich łączny rozmiar.

## Archiwa i dokumenty PDF

Kliknij ikonę otwartego folderu obok widoków galerii albo naciśnij **Ctrl+O**.
Wybierz ZIP, RAR, 7Z lub PDF. Możesz też przekazać ścieżkę pliku jako argument programu.
Osobne okno zachowuje zaznaczenie w galerii. Po lewej stronie wybierasz zdjęcie
z archiwum, również z podkatalogu, albo stronę PDF. Przycisk listy ukrywa ten panel.

| Skrót | Działanie |
|---|---|
| ← / → lub PgUp / PgDn | Poprzednie lub następne zdjęcie albo strona |
| Home / End | Pierwsza lub ostatnia pozycja |
| Ctrl + rolka, + / − | Zmiana powiększenia |
| 0 | Dopasowanie do okna |
| Esc | Zamknięcie podglądu |

Program odczytuje wybrany obraz w pamięci, bez zapisywania plików z archiwum.
Pokazuje pierwszą klatkę animacji i pierwszą stronę TIFF. Nie obsługuje podawania
haseł ani łączenia wieloczęściowych archiwów. Limit wynosi 50 000 wpisów lub stron
i 128 MiB na rozpakowany obraz. W archiwach ciągłych odczyt późniejszego pliku może
wymagać rozpakowania poprzednich danych. W tym trybie limit wynosi 512 MiB na odczyt.

PDF korzysta z dołączonej biblioteki PDFium, a archiwa z SharpCompress. Nie trzeba instalować
zewnętrznego czytnika PDF ani programu do rozpakowywania. Starszy aktualizator może poprosić
o ponowne pobranie pełnego pakietu, aby uzupełnić biblioteki.

## Ustawienia przeglądania

Przy pierwszym uruchomieniu bez zapisanej preferencji program odczytuje motyw
aplikacji Windows. Dla trybu jasnego lub przy braku ustawienia używa kremowej
palety. W **Ustawienia → Wygląd** przełącznik **Ciemny motyw** zapisuje własny
wybór. Przywrócenie ustawień domyślnych ponownie odczytuje motyw Windows.

Opcja **Na pełnym ekranie zmieniaj zdjęcia rolką myszy** w tej samej sekcji
przełącza rolkę na nawigację. Obrót w dół pokazuje następne zdjęcie, a w górę
poprzednie. Z przytrzymanym **Ctrl** rolka zawsze zmienia skalę wokół kursora.
Dotyczy to również otwierania pliku z terminala lub menedżera plików.
Podgląd korzysta z kolejności sortowania galerii. Program szuka własnego
pliku INI obok EXE, a następnie w profilu użytkownika. Sam katalog roboczy
przekazany przez inny program nie wpływa na wybór konfiguracji.

W **Ustawienia → Wygląd** włącz **Nazwy plików pod miniaturami w jednym wierszu**,
aby skracać podpisy do szerokości miniatury. Wielokropek oznacza, że część nazwy
jest ukryta. Po najechaniu na podpis zobaczysz pełną nazwę. Domyślnie długie
nazwy zawijają się do kolejnych wierszy.

W panelu **Ustawienia → Filtry zdjęć i katalogów** wpisz rozszerzenia, np.
`jpg, jpeg, png`. Wielkość liter i kropka przed rozszerzeniem są opcjonalne.
Domyślny filtr starszych wersji rozszerza się jednorazowo. Własny filtr pozostaje
bez zmian. Widoczność w galerii jest niezależna od skojarzeń w Windows.

- **Wyklucz katalog** ukrywa całą gałąź. **Wyklucz pliki** ukrywa wyłącznie
  wybrane ścieżki. Wykluczenia nie usuwają plików ani nie blokują ich otwarcia
  bezpośrednio z Eksploratora Windows.
- **Ukryj katalogi bez zdjęć** zachowuje katalogi prowadzące do widocznych
  zdjęć w podkatalogach. Licznik przy nazwie pokazuje zdjęcia bezpośrednio
  w danym katalogu. Ukryte korzenie nadal są na liście **Przeglądane katalogi**.
- **Zastosuj filtry** zapisuje reguły w pliku INI i ponownie skanuje drzewo.
  **Cofnij zmiany filtrów** wczytuje ostatnio zapisane reguły.
- **Przywróć ustawienia domyślne** po potwierdzeniu resetuje filtry,
  wykluczenia, wygląd, widok i sortowanie. Zachowuje listę przeglądanych
  katalogów, rozmiar i położenie okna oraz informacje o instalacji.

## Automatyczne odświeżanie katalogu

Po dodaniu, nadpisaniu, zmianie nazwy lub usunięciu obrazu w innym programie
przeglądarka aktualizuje listę otwartego katalogu i licznik plików w drzewie.
Grupuje powiadomienia z krótkiego odstępu czasu. Uwzględnia wybrane formaty,
wykluczenia i sortowanie. Zmiany na dalszych stronach trafiają do kolejki.

W galerii miniatur pozostają zaznaczone zdjęcia i położenie widocznego
wiersza. Po usunięciu jedynego zaznaczonego zdjęcia program wybiera
zdjęcie na jego miejscu lub ostatnie dostępne. Gdy inna aplikacja jeszcze
zapisuje obraz, przeglądarka przez kilka sekund ponawia próbę odczytu.

Obserwowany jest tylko bieżący katalog, bez podkatalogów, wyników
wyszukiwania i wirtualnych albumów. Jeśli nośnik nie przekazuje powiadomień
lub plik pozostaje zablokowany, po zakończeniu zapisu ponownie otwórz katalog.

## Historia katalogów i powrót do zdjęcia

Strzałki na początku paska narzędzi oraz **Alt+←** i **Alt+→** prowadzą
do poprzedniego i następnego katalogu. Po cofnięciu i otwarciu innego
katalogu powstaje nowa ścieżka nawigacji. Program pomija niedostępne katalogi.
Historia przejść obejmuje ostatnich 200 odwiedzin i znika po zamknięciu programu.

W zwykłej galerii miniatur program pamięta osobno zaznaczone zdjęcie oraz
pierwszy widoczny wiersz i jego przesunięcie. Możesz przewinąć listę dalej,
pozostawiając zdjęcie zaznaczone poza ekranem. Przy powrocie program wczyta
potrzebne strony po 100 zdjęć. W dużym katalogu może to chwilę potrwać.
Po usunięciu zdjęcia program próbuje przywrócić widoczny wiersz, a jeśli
również on zniknął, wybiera pierwsze zdjęcie. Wyszukiwania i wirtualne
albumy nie zastępują zapisanej pozycji katalogu.

Przy zamykaniu okna ścieżki i pozycje maksymalnie 200 katalogów trafiają
do pliku `%LOCALAPPDATA%\Poligon\GrafikaV2\gallery-positions.json`.
Aby usunąć zapamiętane pozycje, zamknij program i usuń ten plik.

## Pamięć podręczna miniaturek

W **Ustawienia → Pamięć podręczna miniaturek** wybierz tryb i kliknij **Zastosuj**.

- **Z bazą na dysku** przyspiesza ponowne otwieranie katalogów po restarcie.
- **Bez bazy** tworzy miniatury ze zdjęć w miarę potrzeb. Nie korzysta z bazy przy przeglądaniu i nie zapisuje nowych podglądów na dysku.

Oba tryby korzystają z bufora RAM. Jego docelowy limit to 128 miniatur lub 28 MiB.
Widoczne miniatury i sąsiednie wiersze mają pierwszeństwo, więc duże okno może przekroczyć limit.
Domyślnie program zachowuje miniatury na dysku do 90 dni od użycia, z limitem
2048 MiB. Pierwsze otwarcie może potrwać dłużej, ponieważ program przygotowuje
bazę. Przy kolejnych otwarciach sprawdza ścieżkę, rozmiar, czas modyfikacji
pliku oraz opcję automatycznego obrotu EXIF. Zmiana zawartości bez zmiany
rozmiaru i czasu modyfikacji może wymagać ręcznego wyczyszczenia pamięci.

- Limit można ustawić od 256 do 8192 MiB. Po zapełnieniu bazy program usuwa
  najdawniej używane miniatury partiami. Po wyłączeniu tej opcji wstrzymuje
  dodawanie wpisów, które się nie mieszczą. Obniżenie limitu może usunąć starsze wpisy.
- Przy uruchomieniu i zastosowaniu ustawień program usuwa wygasłe wpisy
  i opcjonalnie sprawdza brakujące pliki lokalne. Pomija ścieżki UNC.
- **Odśwież** pokazuje liczbę miniatur i wielkość bazy. **Otwórz katalog**
  prowadzi do `%LOCALAPPDATA%\Poligon\GrafikaV2\ThumbnailCache`.
- Baza SQLite zawiera pełne ścieżki i podglądy, które mogą pozostać po
  usunięciu zdjęć. Aby zaprzestać zapisu i usunąć dotychczasowe wpisy,
  wybierz **Bez bazy**, kliknij **Zastosuj**, następnie **Wyczyść pamięć**.
  Czyszczenie pozostawia pustą bazę. Zdjęcia, oceny, tagi i albumy są bezpieczne.

## Podgląd pełnoekranowy

Dwuklik zdjęcia lub Enter na wybranej miniaturze otwiera podgląd.
Podgląd korzysta z kolejności i filtrów galerii. Po osiągnięciu 75% wczytanej
listy zleca pobranie kolejnych 100 zdjęć. Na granicy stron wystarczy nacisnąć
strzałkę raz. Po zamknięciu podglądu galeria zaznacza ostatnio oglądane zdjęcie.

| Sterowanie | Działanie |
|---|---|
| ← / → | Poprzednie lub następne zdjęcie |
| Kółko myszy | Domyślnie zmiana skali, opcjonalnie zmiana zdjęcia |
| Ctrl + kółko myszy | Zmiana skali wokół kursora |
| + / − | Zmiana skali względem środka widoku |
| Przeciąganie lewym przyciskiem | Przesuwanie powiększonego zdjęcia |
| 0 / 1 | Dopasowanie do ekranu / jeden piksel zdjęcia na piksel ekranu |
| Dwuklik w podglądzie | Przełączenie dopasowania i skali 1:1 |
| M | Przejście na następny monitor |
| Delete | Przeniesienie wyświetlanego zdjęcia do Kosza |
| Esc | Zamknięcie podglądu |
| Enter | Powrót do galerii lub otwarcie okna głównego po uruchomieniu pliku z Eksploratora |

Pasek sterowania jest początkowo ukryty. Aby go pokazać, przesuń wskaźnik
do górnej krawędzi ekranu. Po odsunięciu wskaźnika w dół pasek znika.
W **Ustawienia → Wygląd** możesz zmienić dopasowanie zdjęcia od 50% do 100%
rozmiaru dostępnego na ekranie. Domyślne 95% pozostawia niewielki margines.
Ustawienie nie zmienia skali 1:1.

## Pokaz slajdów

W galerii lub na liście plików zaznacz zdjęcie i naciśnij **F5**. Bez zaznaczenia
pokaz zacznie się od pierwszego zdjęcia. W podglądzie pełnoekranowym użyj
**spacji**, **F5** lub przycisku **▶ / Ⅱ** na pasku przy górnej krawędzi.
Te same przyciski wstrzymują i wznawiają pokaz. **Esc** zamyka podgląd.
Ręczne przejście do innego zdjęcia lub próba usunięcia pliku wstrzymuje pokaz.

W **Ustawienia → Wygląd → Pokaz slajdów** ustaw czas od 1 do 60 sekund
(domyślnie 5 sekund) i opcjonalnie włącz powtarzanie od początku.
Czas liczy się od wczytania zdjęcia. Pokaz zachowuje filtry i kolejność galerii,
doładowuje kolejne strony i pomija nieczytelne obrazy. Domyślnie kończy się
na ostatnim czytelnym zdjęciu, pozostawiając podgląd otwarty.

## Porównywanie dwóch zdjęć

W głównej galerii przytrzymaj **Ctrl** i zaznacz dwie miniatury. Wybierz
**Porównaj zdjęcia…** z menu kontekstowego, kliknij ikonę porównania na pasku
lub naciśnij **Ctrl+Shift+P** na liście miniatur. Zdjęcia otworzą się obok siebie
w kolejności galerii. Możesz również wybrać zdjęcia z różnych katalogów
w albumie lub wynikach wyszukiwania.

Rolka powiększa obraz wokół kursora, a przeciąganie lewym przyciskiem myszy
przesuwa widok. W oknie porównania rolka zawsze służy do zmiany skali.
Domyślnie oba panele pokazują odpowiadający sobie fragment zdjęcia.
Wyłącz **Synchronizuj widoki**, aby ustawić je niezależnie. Po ponownym
włączeniu oba panele przyjmą ustawienia ostatnio używanego widoku.

| Klawisz | Działanie |
|---|---|
| 0 | Dopasuj oba zdjęcia do ich paneli |
| 1 | Wyświetl jeden piksel zdjęcia na piksel monitora |
| X | Zamień strony bez ponownego odczytu plików |
| Esc | Wróć do galerii z zachowanym zaznaczeniem |

Pod zdjęciami widać nazwy plików, wymiary i skalę. Najedź na nazwę, aby
sprawdzić ścieżkę. Podgląd uwzględnia ustawienie orientacji EXIF i nie
modyfikuje plików.

## Edytor obrazów

Zaznacz zdjęcie w galerii i otwórz edytor. Przeciągnij myszą po zdjęciu
i wybierz **Przytnij do zaznaczenia**. Przy zmianie rozmiaru wystarczy
wpisać jeden wymiar, jeśli zaznaczono **Zachowaj proporcje**.
Limit rozmiaru docelowego wynosi 32 768 px na bok i 64 mln pikseli łącznie.

- **Kadrowanie** pozwala zaznaczyć dowolny obszar albo wybrać 1:1, 4:3,
  16:9 lub własną parę liczb całkowitych, np. 2:3 dla pionowego zdjęcia.
  Wybrana proporcja musi mieścić się w zaznaczeniu w pełnych pikselach.
- **Histogram RGB i próbnik** pokazuje rozkład składowych podglądu
  z pominięciem całkowicie przezroczystych pikseli. Kliknij zdjęcie prawym
  przyciskiem, aby pobrać kolor, a potem wartość HEX lub RGB, aby ją skopiować.
  Próbnik ustawia też kolor tekstu i kształtów.
- **Korekcja kolorów** umożliwia zmianę nasycenia oraz składowych RGB.
  Ustaw nasycenie na −100, aby usunąć kolor.
- **Filtry** obejmują wyostrzanie, rozmywanie i medianową redukcję szumu.
  Ustaw siłę efektu i kliknij nazwę filtra.
- **Tekst, znaki wodne i kształty** korzystają z zaznaczenia na zdjęciu.
  Wpisz tekst lub wybierz plik PNG albo JPEG jako logo. Bez zaznaczenia
  napis lub logo trafia do prawego dolnego rogu. Dla prostokąta i elipsy
  zaznaczenie jest wymagane. Krycie reguluje suwak. Po zatwierdzeniu
  element staje się częścią obrazu. Możesz go cofnąć przez Ctrl+Z.

Przy samym obrocie zgodnego JPEG edytor stosuje [bezstratną transformację GDI+](https://learn.microsoft.com/en-us/windows/win32/gdiplus/-gdiplus-transforming-a-jpeg-image-without-loss-of-information-use).
Oba wymiary muszą być podzielne przez 16. Edytor zachowuje do tego celu
oryginalny strumień JPEG do 32 MiB, dla 8-bitowych obrazów w skali szarości
lub z trzema składowymi i bez lustrzanej orientacji EXIF. Po zapisaniu
sprawdź komunikat **Bezstratny obrót JPEG**. Przy innych operacjach
lub braku obsługi transformacji zapis JPEG wykorzystuje zwykłą kompresję.

**Sepia** nadaje zdjęciu odcienie brązu i zachowuje przezroczystość.
Korekty jasności, kontrastu i kolorów widać od razu na podglądzie. **Zastosuj**, następna
operacja lub zapis przenoszą korektę na obraz w pełnej rozdzielczości.
**Ctrl+Z** cofa zmianę, **Ctrl+Y** ją ponawia. Historia mieści do 24
cofnięć i skraca się przy dużych obrazach.

**Ctrl+S** zapisuje po potwierdzeniu, a **Ctrl+Shift+S** pozwala wybrać
nowy plik JPEG lub PNG. Po zapisie kopii dalsza praca dotyczy tej kopii.
PNG zachowuje przezroczystość. Przy odczycie JPEG i PNG edytor uwzględnia
orientację EXIF. Aby zapisać bez danych EXIF, w tym współrzędnych GPS,
odznacz **Zachowaj EXIF**. Edytor nie przenosi osobnych bloków XMP ani IPTC.

## Właściwości zdjęć, EXIF i dane AI

W galerii zaznacz zdjęcie i kliknij **Właściwości zdjęcia · EXIF i AI** pod miniaturami.
Przełącznik **ⓘ** obok lupy ukrywa i przywraca ten przycisk wraz z panelem.
Na pełnym ekranie użyj przycisku **EXIF i AI** lub klawisza **I**. Panel pokazuje
nazwę pliku, format, wymiary zapisane w pliku i rozmiar. Przełączenie zdjęcia
odświeża zawartość panelu. Kolejne kliknięcie ukrywa panel.

### Dane AI w plikach PNG

Rozwiń **Dane AI**. Przy wyborze **Prompt** obok tekstu głównego pojawia się
rozpoznany prompt negatywny. Wybierz **Prompt negatywny** z listy, aby
przeczytać go na całej szerokości. Przeciągnij uchwyt nad listą w górę lub
w dół albo użyj przycisku **↕**, aby zmienić wysokość podglądu.
**Kopiuj** pobiera całą treść wybranego pola,
również gdy podgląd jest skrócony. EXIF nie jest wymagany.

Program rozpoznaje tekst `parameters` z AUTOMATIC1111 i JSON `prompt` oraz
`workflow` z ComfyUI. Wyświetla dostępne prompty, model, ziarno (Seed),
liczbę kroków, sampler i CFG. W ComfyUI podsumowanie korzysta z pierwszego
KSampler lub KSamplerAdvanced i rozpoznanych połączeń w `prompt`,
również przez pośrednie węzły tekstowe i ControlNet.
Cały zapis `workflow` można przeczytać jako JSON. Program nie uruchamia
węzłów i nie zmienia zdjęcia.

Limit bloków tekstowych PNG wynosi łącznie 4 MiB, a rozpakowanych danych AI
2 MiB. Błąd odczytu jest sygnalizowany osobno. Brak danych AI oznacza, że
plik nie zawiera rozpoznanych wpisów, i nie przesądza o pochodzeniu obrazu.

### EXIF

Znacznik **EXIF** na miniaturze oznacza rozpoznany blok metadanych w JPEG, PNG
lub WebP. Dostępne pola obejmują
orientację, datę wykonania, producenta i model, ISO, przysłonę, ogniskową,
czas ekspozycji i GPS.

### Edycja EXIF i mapa

W panelu właściwości w galerii lub na pełnym ekranie wybierz **Edytuj EXIF**.
Dla JPEG i PNG możesz dodać lub zmienić autora, opis, prawa autorskie,
datę wykonania i współrzędne GPS, także w zdjęciu bez wcześniejszego EXIF.
Datę wpisz np. jako `2025-08-16 14:30:00`. Tekst jest zapisywany w UTF-8.
Starsze czytniki obsługujące tylko ASCII mogą inaczej wyświetlać polskie znaki.
WebP pozostaje w trybie odczytu.

- **Pokaż na mapie** wyświetla marker na lokalnej mapie przeglądowej.
  Suwak przybliża okolicę punktu. W trybie edycji kliknięcie wskazuje nowe
  miejsce. Dokładne współrzędne wpisz w stopniach dziesiętnych, z przecinkiem
  lub kropką. Dla południa i zachodu użyj wartości ujemnych.
- Tylko przycisk **OpenStreetMap ↗** przekazuje współrzędne zewnętrznemu
  serwisowi i otwiera szczegółową mapę w przeglądarce.
- **Zapisz kopię…** wymaga nowej nazwy i tego samego rozszerzenia.
  **Zapisz w oryginale** wymaga potwierdzenia. Program sprawdza, czy plik
  nie zmienił się na dysku, i podmienia blok EXIF bez ponownej kompresji
  obrazu. Bloki tekstowe PNG z danymi AI pozostają bez zmian.
- **Wyczyść GPS** usuwa lokalizację EXIF po zapisaniu formularza. Inne
  źródła lokalizacji, np. XMP, mogą nadal zawierać współrzędne. Edycja
  pojedynczych pól nie jest funkcją anonimizacji całego pliku.

Mapa korzysta z danych [Natural Earth](https://www.naturalearthdata.com/about/terms-of-use/)
w domenie publicznej. Kontury [lądów](https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_110m_land.geojson)
i [granic](https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_110m_admin_0_boundary_lines_land.geojson)
w skali 1:110 mln są wbudowane w program.

W **Ustawienia → Wygląd** można wyłączyć domyślne obracanie i odbijanie
miniatur i zdjęć na pełnym ekranie według EXIF. Przeglądanie nie zmienia plików.
Edytor nadal uwzględnia orientację podczas otwierania i normalizuje ją przy zapisie.

## Biblioteka zdjęć

Nad drzewem katalogów pojawia się **Biblioteka**, gdy dodasz pierwsze oznaczenie
lub utworzysz album. Kliknij **♥ Ulubione**, nazwę albumu, tag lub ocenę,
aby otworzyć galerię z pasującymi zdjęciami. Puste grupy są ukryte.
Po usunięciu ostatniego serca znika skrót do ulubionych. Wirtualne gałęzie
nie zmieniają układu katalogów ani położenia zdjęć.

W widoku miniatur otwórz panel przyciskiem **♡** na górnym pasku. Serce
w panelu dodaje zaznaczone zdjęcia do ulubionych. Jeśli wszystkie zaznaczone
są już ulubione, ponowne kliknięcie usuwa je z ulubionych. Kliknij jedną
z pięciu gwiazdek, aby ustawić ocenę, albo **×**, aby ją wyczyścić.

- **Ulubione** wyświetla wszystkie ulubione zdjęcia. Wybierz ocenę i kliknij
  **Pokaż**, aby zobaczyć zdjęcia z dokładnie taką liczbą gwiazdek.
  Drzewo pokazuje tylko używane oceny. Zdjęcie z 5 ★ trafia wyłącznie do grupy 5 ★.
- **Tagi** pozwalają wpisać lub wybrać tag, przypisać go do zaznaczenia,
  odpiąć albo wyświetlić oznaczone nim zdjęcia.
- **Usuń z…** pojawia się, gdy przynajmniej jedno zaznaczone zdjęcie jest w ulubionych,
  ma tag lub należy do albumu. W panelu biblioteki obok każdego przypisania widać
  liczbę zdjęć. **Odepnij** usuwa tylko to przypisanie, zachowując pliki i oceny.
- Kliknij zaznaczoną miniaturę prawym przyciskiem i wybierz **Dodaj do… → Oceny**
  lub **Tagi**, **Ulubione** albo **Albumy**. Wybór istniejącego tagu oznaczy wszystkie zaznaczone
  zdjęcia. **Nowy tag…** otworzy panel boczny. Wpisz nazwę i wybierz **Przypisz**.
- Przeciągnij jedno lub kilka zdjęć na **Ulubione**, nazwę albumu, tag albo
  ocenę w drzewie **Biblioteka**. Ponowne upuszczenie zachowuje serduszko
  i nie tworzy duplikatów. Zdjęcia zachowują poprzednie albumy i tagi.
  Wybrana liczba gwiazdek zastępuje poprzednią ocenę. Pliki pozostają na miejscu.
- **Albumy wirtualne** mogą łączyć zdjęcia z różnych katalogów. Wpisz nazwę
  i kliknij **Dodaj**, aby utworzyć album z zaznaczenia. W sekcji **Zarządzaj
  albumami** można też utworzyć pusty album, zmienić nazwę lub usunąć album.
  Z menu **Dodaj do… → Albumy** wybierz istniejący album albo **Nowy album…**.
  W panelu bocznym wpisz nazwę i kliknij **Dodaj**, aby utworzyć album z zaznaczenia.

Jedno zdjęcie może mieć wiele tagów i należeć do kilku albumów. **Odepnij**
usuwa przypisanie. Usunięcie albumu pozostawia pliki na dysku. Klawisz
**Delete** w galerii nadal przenosi zaznaczone pliki do Kosza.
W widoku biblioteki działają sortowanie, wyszukiwanie i wykluczenia z ustawień.
Przycisk **Wróć do katalogu** zamyka widok kolekcji.

Biblioteka jest zapisywana lokalnie w `%LOCALAPPDATA%\Poligon\GrafikaV2\biblioteka.json`.
Zmiany nazw i przenoszenie w programie aktualizują ścieżki. Zmiany wykonane
poza programem mogą zerwać przypisania. Brakujące pliki są pomijane w galerii.

## Kopia biblioteki nie zawiera zdjęć

W **Ustawieniach** lub w panelu **Biblioteka** wybierz **Kopie i naprawa biblioteki…**.
Kopia JSON zawiera pełne ścieżki, ulubione, oceny, tagi i albumy, w tym puste.
**Zdjęcia skopiuj osobno, najlepiej na inny dysk.** Przywrócenie biblioteki
nie odzyska usuniętych plików zdjęć.

- **Zapisz kopię…** zapisuje nowy plik w wybranym miejscu. Warto przechowywać
  kopię na innym dysku. Wybierz wolną nazwę pliku.
- **Przywróć z kopii…** po potwierdzeniu zastępuje bibliotekę stanem z kopii.
  Można w ten sposób odzyskać również uszkodzoną bibliotekę.
- W podkatalogu **Kopie** obok biblioteki plik **biblioteka-poprzednia.json**
  przechowuje stan sprzed ostatniej zwykłej zmiany istniejącej biblioteki.
  Przed naprawą i przywróceniem program tworzy oddzielne kopie z datą.
  Jeśli nie uda się zabezpieczyć istniejącego pliku, zmiana jest wstrzymywana.

### Odzyskiwanie powiązań po przeniesieniu zdjęć

Po przeniesieniu zdjęć poza programem kliknij **Wybierz katalog…** i wskaż
nowe miejsce. Program szuka brakujących zdjęć po nazwie z rozszerzeniem
w katalogu i jego podkatalogach z uwzględnieniem filtrów przeglądania.
Sprawdź każdą propozycję, bo różne zdjęcia mogą mieć tę samą nazwę.
W razie kilku dopasowań wybierz ścieżkę z listy. Po zmianie nazwy użyj
**Wskaż…**. Zaznacz właściwe wiersze i kliknij **Zapisz powiązania**.
Zmieniają się tylko ścieżki w bibliotece. Program ponownie sprawdza cele
i odrzuca całą grupę w razie konfliktu z innym oznaczonym zdjęciem.

## Wyszukiwanie i filtrowanie

Gałąź **Wyszukiwane** w lewym panelu zawiera zatwierdzone zapytania z bieżącej
sesji, od najnowszego. Kliknięcie wpisu przywraca kryteria i ponawia wyszukiwanie
w pierwotnym katalogu lub zakresie biblioteki. Najedź na wpis, aby zobaczyć pełny
opis. Przycisk **×** obok nazwy gałęzi czyści historię bez zamykania wyników.
Historia nie jest zapisywana na dysku i znika po zamknięciu programu.

W galerii kliknij **lupę** obok przycisku edycji, wpisz fragment nazwy pliku
i naciśnij **Enter** lub kliknij **Szukaj**. Animowana klepsydra obok napisu
„Wyszukiwanie…” sygnalizuje trwające wyszukiwanie. Ponowne kliknięcie lupy
ukrywa pasek bez usuwania filtrów.
Wielkość liter nie ma znaczenia. **Filtry wyszukiwania** pozwalają zawęzić
wyniki według daty modyfikacji pliku, rozmiaru w KiB (1 KiB = 1024 bajty)
oraz szerokości i wysokości w pikselach przed obrotem EXIF. Granice zakresów
są włączne. Puste pole pomija dany warunek. Wszystkie podane warunki muszą
być spełnione.

**Uwzględnij podkatalogi** rozszerza wyszukiwanie na widoczne podkatalogi
z zachowaniem wykluczeń. Program pomija dowiązania katalogów. Przeszukuje
cały zakres przed podziałem na strony. **Wyczyść** przerywa wyszukiwanie
i przywraca widok katalogu. Zmiana katalogu lub wyjście z galerii resetuje filtry.

**Tylko duplikaty** grupuje pliki o takim samym rozmiarze i skrócie SHA-256
wśród wyników spełniających pozostałe warunki. Wszystkie kopie mają ten sam
numer grupy. Zmiana metadanych lub kompresji może zmienić wynik porównania.
Wyszukiwanie niczego nie usuwa.

Kliknij prawym przyciskiem ścieżkę zaznaczonego zdjęcia na pasku stanu
i wybierz **Kopiuj**, aby skopiować pełną ścieżkę jako tekst.

### Zdjęcia podobne wizualnie

Zaznacz jedną miniaturę w głównej galerii i naciśnij **Ctrl+Shift+F**.
Możesz też wybrać **Znajdź podobne** z menu
kontekstowego albo z panelu **Lupa → Filtry wyszukiwania**. Program porównuje
zdjęcia w bieżącym katalogu lub zakresie biblioteki, również poza wczytanymi
stronami. Uwzględnia pozostałe filtry, wykluczenia, opcję podkatalogów i obrót
według EXIF. Wyszukiwanie podobnych wyłącza tryb **Tylko duplikaty** i odwrotnie.

Jeśli wzorzec spełnia filtry, zobaczysz go na pierwszej pozycji. Kolejne zdjęcia
są ułożone od najwyższego wyniku. Licznik podobnych pomija sam wzorzec.
Zmień próg suwakiem (40–100%, domyślnie 80%) i kliknij **Szukaj**.
Przycisk **×** obok progu usuwa wzorzec i zachowuje pozostałe filtry.
**Wyczyść** przerywa wyszukiwanie i usuwa wszystkie warunki.
Do sprawdzenia szczegółów zaznacz wzorzec i wynik, a następnie naciśnij **Ctrl+Shift+P**.

Porównanie odbywa się lokalnie na siatce 24 × 24 piksele. Wynik opisuje zgodność
kolorów i rozkładu jasności. Pomaga znaleźć kopie o zmienionym rozmiarze,
kompresji lub jasności. Mocne kadrowanie lub zmiana perspektywy mogą obniżyć
wynik. Algorytm nie rozpoznaje osób ani obiektów. Nawet 100% nie gwarantuje
identycznej zawartości plików. Do takiej kontroli służy **Tylko duplikaty**.

## Kopiowanie i przenoszenie

W **Ustawienia → Kopiowanie i przenoszenie** możesz wyłączyć okno postępu
lub ustawić minimalną liczbę plików (domyślnie 2). Przy włączonej opcji
okno pojawia się dla każdego katalogu. Bez okna nie można anulować ani cofnąć
operacji. Katalog możesz przeciągnąć na inny katalog w drzewie.
Przytrzymaj Ctrl podczas przeciągania, aby skopiować zawartość.

- **Anuluj** lub **Esc** zatrzymuje dalsze operacje po bieżącym pliku.
  Gotowe elementy zostają w miejscu docelowym.
- **Cofnij** działa do zamknięcia okna, również po anulowaniu. Przywraca
  przeniesione elementy bez nadpisywania zajętych ścieżek. Kopie usuwa
  po sprawdzeniu zgodności z oryginałami. Jeśli wystąpi konflikt, okno
  pokaże ścieżkę i przyczynę. Po usunięciu konfliktu można ponowić cofanie.
- Po udanym kopiowaniu lub przenoszeniu okno zamyka się po 3 sekundach.
  W tym czasie możesz wybrać **Cofnij**. Po anulowaniu lub błędzie okno czeka na
  decyzję. **Zamknij** usuwa historię cofania tej serii.

## Operacje grupowe

Zaznacz zdjęcia za pomocą **Ctrl** lub **Shift**. **Ctrl+A** zaznacza wszystkie
już wczytane zdjęcia, również poza ekranem. Kolejne naciśnięcie usuwa zaznaczenie.
Kliknij ikonę stosu zdjęć na pasku galerii lub wybierz **Operacje grupowe…**
z menu pod prawym przyciskiem myszy. Sprawdź liczbę wybranych zdjęć w oknie.

- **Eksportuj kopie** zapisuje pojedyncze zdjęcia w wybranym folderze jako
  PNG albo JPEG. Domyślnie rozdzielczość pozostaje bez zmian. Opcjonalnie
  ustaw maksymalną długość dłuższego boku w pikselach. Mniejsze obrazy
  nie są powiększane. PNG zachowuje przezroczystość. Przy JPEG można ustawić
  jakość od 1 do 100. Eksport pomija obrazy wieloklatkowe.
- **Zachowaj EXIF** przenosi rozpoznane dane EXIF, w tym GPS. Odznacz tę opcję,
  aby je pominąć. Eksport uwzględnia orientację aparatu również po wyłączeniu
  zapisu EXIF. Osobne bloki XMP i IPTC nie są przenoszone.
- **Zmień nazwy oryginałów** nadaje nazwy w kolejności galerii, np.
  `Urlop_0001.jpg`, `Urlop_0002.png`. Pliki pozostają w swoich katalogach.
  Zajęta nazwa blokuje przygotowanie planu. Zmiana nazw wymaga potwierdzenia.

Kliknij **Przygotuj podgląd**. Przed uruchomieniem sprawdź ścieżki docelowe.
Eksport dodaje numer do zajętej nazwy. Jeśli po podglądzie pojawi się plik
o wybranej nazwie, operacja go pominie i zgłosi błąd. **Anuluj operację**
zatrzymuje dalsze przetwarzanie. Wykonane zmiany nazw i zapisane kopie
pozostają na dysku. Wynik każdego pliku jest widoczny w kolumnie **Stan**.

Okno operacji grupowych korzysta z belki w motywie aplikacji. Dwukrotne
kliknięcie belki maksymalizuje okno lub przywraca jego rozmiar. Zamknięcie
podczas pracy najpierw zleca anulowanie operacji.

## Formaty i dekodery

W **Ustawienia → Formaty i dekodery** zaznacz rozszerzenia widoczne w galerii
i kliknij **Zastosuj filtry**. Panel pokazuje mechanizmy odczytu, obsługę
animacji i zapisu. Dostępność dekodera nie gwarantuje odczytu wszystkich wariantów pliku.

- Pełny ekran odtwarza GIF, WebP i APNG (również z rozszerzeniem PNG).
  Miniatury są statyczne. Dla ochrony pamięci duże animacje WebP i APNG
  mogą być pokazane jako pojedynczy obraz. Przy wielostronicowym TIFF użyj
  przycisków po obu stronach licznika stron na górnym pasku.
- Dołączony [Magick.NET Q8 x64](https://www.nuget.org/packages/Magick.NET-Q8-x64/15.1.2)
  uzupełnia dekodery Windows. Obsługa obejmuje JFIF/JPE, WebP, HEIC/HEIF,
  AVIF, ICO/CUR, TGA, PSD (kompozycja), DDS, JXL, HDR, EXR, PCX, PPM, PGM,
  PBM i QOI. SVG obsługuje podzbiór statycznych kształtów bez zewnętrznych zasobów.
  Podgląd i konwersja tych formatów używają 8 bitów na kanał. Kopię zapisz
  w JPG lub PNG. Nie nadpisuj oryginału, aby zachować warstwy, animację lub HDR.
- Dla CR2, CR3, NEF, ARW, DNG, ORF, RAF i RW2 obsługa zależy od aparatu.
  Jeśli podgląd zawodzi, spróbuj [Raw Image Extension](https://apps.microsoft.com/detail/9nctdw2w1bh8).
  Dla zdjęć HEIC/HEIF sprawdź [HEIF Image Extension](https://apps.microsoft.com/detail/9pmmsr1cgpwg)
  i w razie potrzeby [HEVC Video Extensions](https://apps.microsoft.com/detail/9nmzlz57r3t7)
  (możliwa opłata). Kliknij link do Microsoft Store, wybierz instalację i uruchom
  przeglądarkę ponownie. Program sam nie instaluje rozszerzeń.

## Skojarzenia plików w Windows

W ustawieniach można zaznaczyć pojedyncze rozszerzenia, całą grupę lub wszystkie formaty. Licznik przy nazwie grupy pokazuje liczbę zaznaczonych rozszerzeń i ich łączną liczbę.

**Napraw skojarzenia** odtwarza wpisy Poligonu i ikony dla wcześniej zarejestrowanych formatów. Najpierw zapisz lub wycofaj zmiany zaznaczeń. Naprawa zachowuje wybór aplikacji domyślnych w Windows. Sam wpis w kopii zapasowej nie przywraca wyłączonego formatu.

Program tworzy ikony z własnego logo i oznaczenia rozszerzenia w katalogu profilu użytkownika. Pliki ICO i CUR zachowują własny podgląd. Przy starszym wspólnym skojarzeniu Windows może nadal pokazywać ogólną ikonę programu.

Rejestracja wskazuje wykrytą instalację, a w trybie przenośnym bieżący EXE.
W **Ustawienia → Skojarzenia plików** zaznacz rozszerzenia
i kliknij **Zarejestruj wybrane formaty**. Rejestracja dotyczy Twojego konta
i menu „Otwórz za pomocą”. Nie wymaga uprawnień administratora.

Kliknij **Wybierz…** przy rozszerzeniu albo użyj przycisku nad tabelą,
który podpowiada pierwszy zarejestrowany format otwierany przez inny program.
W systemowym oknie wskaż **Poligon Grafika V2** i zatwierdź wybór.
Każdy format wymaga osobnego potwierdzenia. Anulowanie pozostawia bieżący wybór.
Licznik pokazuje, ile zarejestrowanych formatów Windows otwiera już w Poligonie.

Bezpośredni wybór korzysta z nieudokumentowanego interfejsu Windows.
Jeśli jest niedostępny, program otworzy **Ustawienia Windows**. Na karcie
**Poligon Grafika V2** kliknij rozszerzenie, a następnie wybierz program.
Jeśli widzisz listę aplikacji, wyszukaj Poligon.
Po powrocie lista odświeży się automatycznie. Ręczne **Odśwież** odrzuca
niezapisane zaznaczenia.

Zielony znacznik oznacza, że Windows otwiera plik w Poligonie. Pomarańczowy
wskazuje dostępność Poligonu do wyboru, a szary brak rejestracji.

Przed włączeniem formatu program zapisuje poprzedni identyfikator ProgID w
`HKCU\Software\Poligon\GrafikaV2\AssociationBackup\<rozszerzenie>`.
Pusta wartość oznacza brak wpisu. Aby wrócić do wcześniejszego programu,
sprawdź podpowiedź po najechaniu na wiersz, wybierz go w Windows, odznacz format w Poligonie
i zastosuj zmiany. Program nie nadpisuje chronionego klucza UserChoice.

## Język aplikacji

Wybierz **Ustawienia → Język aplikacji**. Zmiana działa od razu. Program
zapisuje wybór jako `LanguageCode` w sekcji `[General]` pliku INI.
Bez zapisanego wyboru sprawdza język interfejsu Windows, a gdy go nie
rozpoznaje, wybiera angielski.

Wszystkie cztery słowniki zawierają ten sam zestaw wpisów. **Ukraiński i japoński
to automatycznie wygenerowane tłumaczenia testowe.** Mogą zawierać błędy.

Potrzebujesz innego języka? [Napisz w GitHub Issues](https://github.com/lokijfk/poligon-pezegl-darka-grafiki/issues/new)
i podaj jego nazwę. Dodam zgłoszone języki w kolejnych wydaniach.
Te tłumaczenia również będą tworzone automatycznie.

**Brakujące, puste lub nieprawidłowo sformatowane
wpisy są uzupełniane po angielsku.** W ustawieniach widać autora, procent
przetłumaczonych wpisów oraz listę braków i problemów do skopiowania.

### Jak dodać własny język

1. Kliknij **Otwórz katalog języków**. W folderze
   `%LOCALAPPDATA%\Poligon\GrafikaV2\Languages` pojawi się `Template.txt`.
   Utwórz kopię, np. `fr-FR.txt`. Nazwa `Template.txt` jest zarezerwowana.
2. Otwórz kopię w Notatniku. Uzupełnij nagłówek i wpisuj tekst po pierwszym
   znaku `=`. Pozostaw nazwy sekcji oraz kluczy bez zmian.

   ```ini
   [Language]
   Name=Français
   Code=fr-FR
   Author=Camille

   [UI]
   Settings=Paramètres
   Close=Fermer
   Language=Langue de l’application
   ```

3. Zapisz plik w kodowaniu **UTF-8**. Wybierz **Odśwież języki** i wybierz
   język z listy. Po kolejnych zmianach wystarczy ponownie odświeżyć listę.

Wiersze zaczynające się od `#` lub `;` to komentarze. Szablon podaje angielski
tekst nad każdym kluczem. Zachowaj parametry takie jak `{0}` i `{1:P0}`,
również gdy zmieniasz kolejność wyrazów. Zapis `\n` oznacza nowy wiersz,
a `\s` spację. Gdy klucz występuje dwa razy, program wybiera pierwszy poprawny
wpis. Limit pliku to 2 MiB.

Oficjalne słowniki są w katalogu `Languages` obok EXE. Własne pliki z tym
samym kodem języka zastępują pojedyncze wpisy oficjalne. Aktualizacje nie
nadpisują katalogu użytkownika. Przy pierwszym przejściu z wersji 2.1.2
rozpakuj ręcznie **cały ZIP**. Starszy aktualizator pomija folder języków.

## Instalacja i migracja

Przy pierwszym otwarciu okna głównego bez wykrytej instalacji pojawi się
jednorazowa podpowiedź. Możesz ją zamknąć krzyżykiem i nadal korzystać
z wersji przenośnej. Instalacja pozostaje dostępna w ustawieniach.

Domyślny katalog to `%LOCALAPPDATA%\Poligon\Przeglądarka grafiki V2`.
Po wybraniu innego katalogu nadrzędnego program pokaże pełną ścieżkę przed
zapisem. Używa własnego nowego podkatalogu. Po instalacji możesz utworzyć
skrót na pulpicie i przejść do wyboru skojarzeń.

Jeśli poprzednia instalacja jest w `%LOCALAPPDATA%\poligon przeglądarka grafiki V2`,
zamknij inne okna i wybierz **Ustawienia → Instalacja i aktualizacje → Przenieś instalację**.
Program instaluje bieżącą wersję z poprzednim INI. Po weryfikacji nowej kopii
zapamięta jej lokalizację w `%LOCALAPPDATA%\Poligon\GrafikaV2\installation.txt`.
Stara kopia pozostaje na dysku. Wybierz aktualizację skrótu, aby uruchamiał
nową wersję. Zdjęcia i plik `biblioteka.json` pozostają na miejscu.

## Przejście z V1

W **Ustawienia → Instalacja i aktualizacje → Poligon V1** znajdziesz dwie niezależne operacje.

- **Importuj z V1** tworzy kopię aktualnego INI V2, łączy obserwowane katalogi
  i rozszerzenia oraz przenosi motyw, widoczność pasków i liczników, kolor
  podświetlenia i sortowanie. Zachowuje bibliotekę i pozostałe ustawienia V2.
- **Usuń V1** po potwierdzeniu przenosi rozpoznane pliki instalacji V1 i jej
  skróty z pulpitu bieżącego użytkownika do Kosza. Usuwa rejestrację V1
  i jej wpisy „Otwórz za pomocą”. Jeśli V1 jest nadal programem domyślnym,
  najpierw zmień wskazane skojarzenia w ustawieniach Windows.

Jeśli chcesz zachować preferencje V1, najpierw wykonaj import. Przed usunięciem
program zapisuje kopię INI V1 i wpisów rejestru w katalogu `V1-backup`
w profilu V2. Zdjęcia i inne nierozpoznane pliki pozostają na miejscu.

## Sprawdzanie aktualizacji

Po otwarciu głównego okna program domyślnie pyta GitHub o najnowsze stabilne
wydanie. Przy nowszej wersji obok koła zębatego pojawia się bursztynowa kropka.
Nie otwiera się żadne okno. W **Ustawienia → Instalacja i aktualizacje** można
wyłączyć sprawdzanie przy starcie, użyć **Sprawdź teraz** i przeczytać opis wydania.
Reset wyglądu i filtrów zachowuje tę preferencję.

1. **Pobierz i sprawdź** pobiera ZIP i porównuje jego SHA-256 z plikiem sumy i danymi
   z API GitHuba. Oba źródła pochodzą z tego samego wydania. Paczka pozostaje
   w pamięci do zamknięcia programu.
2. Zapisz zmiany. **Uruchom nową wersję** po potwierdzeniu rozpakowuje program w
   `%LOCALAPPDATA%\Poligon\GrafikaV2\Pakiety`, otwiera go i zamyka bieżącą kopię.
3. Instalację w profilu potwierdź osobno. Możesz też pozostać przy kopii z katalogu
   pakietu. Dotychczasowy katalog przenośny pozostaje bez zmian.

Po aktualizacji instalator pokazuje ścieżkę kopii poprzedniej wersji.
Aby wrócić, zamknij wszystkie okna programu, uruchom EXE z tej kopii i w ustawieniach
wybierz **Aktualizuj z katalogu** (w 2.0.0 **Aktualizuj**). Zachowasz bieżące
ustawienia z profilu. Kopia programu nie jest kopią biblioteki zdjęć.

W razie nieoczekiwanego błędu sprawdź `%LOCALAPPDATA%\Poligon\GrafikaV2\Log`.
Przed udostępnieniem dziennika usuń prywatne ścieżki i nazwy zdjęć.

## Plany na przyszłość

### Motywy – do zrobienia w przyszłości

- [ ] Sprawdzić, które kolory motywów można bezpiecznie zmieniać, i umożliwić
  ręczny wybór kolorów tła, tekstu, paneli i akcentów tam, gdzie pozwalają
  na to kontrolki. Uwzględnić podgląd zmian i przywracanie domyślnej palety.

### Pokaz slajdów – do zrobienia w przyszłości

Po przetestowaniu całego programu w praktyce wrócimy do poniższych pomysłów.
Lista pozostaje otwarta.

- [ ] Losowa kolejność bez powtórzeń.
- [ ] Przejścia między zdjęciami, w tym łagodne przenikanie.
- [ ] Pokaz tylko zaznaczonych zdjęć.
- [ ] Opcjonalne wyświetlanie nazwy pliku i daty wykonania zdjęcia.
- [ ] Regulacja czasu wyświetlania bez wychodzenia z pełnego ekranu.

## Budowanie wydania

W PowerShellu 7 x64 dla Windows uruchom `.\Build-Release.ps1` z katalogu
rozwiązania. Skrypt tworzy osobny katalog w `artifacts`, sprawdza listę plików
i wersję aplikacji, a następnie generuje archiwum ZIP i sumę SHA-256.

## Testy automatyczne

Do uruchomienia testów potrzebny jest Windows z SDK .NET obsługującym
`net10.0-windows` i środowiskiem .NET Desktop Runtime 10. Przy pierwszym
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
# Trzy procesy WPF odczytują te same 10 000 plików JPEG (20 wzorców).
# Kolejno bez bazy, z pustą bazą i po restarcie z gotowymi miniaturami.
$env:POLIGON_BENCHMARK = '10000'
try {
    dotnet run --project Tests/GallerySmoke/GallerySmoke.csproj -c Release
} finally {
    Remove-Item Env:POLIGON_BENCHMARK
}
```
	
	
