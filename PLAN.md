# Plan rozwoju po wydaniu 2.0.0

Proponowana kolejność prac i podział na wersje.

## 2.1 – Przeglądanie i biblioteka

16. Automatyczne sprawdzanie aktualizacji na GitHubie.
17. Rozbudowa pokazu slajdów.
18. Porównywanie dwóch zdjęć obok siebie.
19. Wyszukiwanie wizualnie podobnych zdjęć.
20. Kopie zapasowe biblioteki i przywracanie powiązań po przeniesieniu zdjęć.
20a. Odczyt metadanych tekstowych z obrazów PNG generowanych przez AI.

### Etap 20a – Dane generowania AI w plikach PNG

- Dodać sekcję **Dane AI** w panelu właściwości w galerii i na pełnym ekranie. Odczyt powinien działać również w plikach bez EXIF.
- Odczytywać bloki tekstowe PNG `tEXt`, `zTXt` i `iTXt` z limitem rozmiaru po dekompresji.
- Rozpoznawać pola `parameters` z AUTOMATIC1111 oraz `prompt` i `workflow` z ComfyUI.
- Pokazywać dostępne dane, w tym prompt, prompt negatywny, model, ziarno losowe (seed), liczbę kroków, sampler i skalę CFG. Udostępnić też widok surowego tekstu lub JSON oraz kopiowanie do schowka.
- Odróżniać brak danych od błędu odczytu. Nie modyfikować obrazu ani nie uruchamiać zapisanych w nim procedur.
- Przetestować polskie znaki, skompresowany tekst, pliki bez metadanych oraz uszkodzone i zbyt duże bloki.

## 2.2 – Języki i organizacja zdjęć (wydano 2.2.2)

21. Pliki językowe UTF-8, obsługa animowanych GIF-ów, operacje na plikach i organizowanie zdjęć w drzewie biblioteki.

## 2.3.0 – Formaty graficzne (etap 25, wydano)

- Wspólny odczyt miniatur i podglądu, rozpoznawanie zawartości, konwersja do JPEG i PNG bez nadpisywania nietypowych oryginałów.
- HEIC/HEIF, AVIF, WebP, JFIF/JPE, ICO/CUR, SVG, TGA, PSD (kompozycja), JXL, DDS, HDR, EXR, PCX, PPM/PGM/PBM, QOI.
- RAW z aparatów (CR2, CR3, NEF, ARW, DNG, ORF, RAF, RW2). Zweryfikować zgodność z różnymi modelami.
- Animacje WebP i APNG, strony TIFF. W ustawieniach pokazać możliwości dekoderów, źródła instalacji i widoczność rozszerzeń.
- Sprawdzić ograniczenia pamięci, uszkodzone obrazy, licencje i aktualizację z 2.2.2 przed publikacją.
- Instalacja w profilu z dyskretną podpowiedzią przy pierwszym uruchomieniu, wyborem katalogu, skrótu i skojarzeń. Migracja dotychczasowej instalacji V2 z zachowaniem kopii.

## 2.3.1–2.3.2 – Skojarzenia plików (wydano)

- Rejestracja i naprawa skojarzeń, grupy formatów, ikony rozszerzeń oraz wybór aplikacji w Windows.

## 2.4 – Wydajność i nawigacja

26. 2.4.0 – Trwała pamięć miniatur w osobnej bazie SQLite. Limit, czas przechowywania, usuwanie najstarszych wpisów i miniatur brakujących zdjęć, statystyki, ręczne czyszczenie i otwieranie katalogu. Porównać 10 000 zdjęć bez bazy, przy pierwszym odczycie i po ponownym otwarciu.
27. 2.4.1 – Pomiary pamięci i optymalizacja RAM dużych galerii.
- 2.4.2 – Historia katalogów w sesji (Alt+← i Alt+→). Przywracanie przesunięcia i ostatniego zaznaczenia w zwykłej galerii dla 200 katalogów również po ponownym uruchomieniu.
- 2.4.3 – Obserwacja otwartego katalogu, aktualizacja miniatur, kolejki i liczników po zmianach plików, z zachowaniem zaznaczenia i przewinięcia galerii. Dopasowanie szerokości nazw rozszerzeń w ustawieniach.

### Pomiary 2.4.0 na 10 000 JPEG

Test Release na jednym komputerze, 20 wzorców 1200 × 1600 i 1600 × 1200,
3583 MiB. Trzy osobne procesy WPF odczytały te same pliki po 100 sztuk.
Czas całej galerii obejmuje przewijanie i oczekiwanie na interfejs.

| Tryb | Pierwsze 100 | Całość | Mediana kolejnej setki | 95. percentyl | Szczyt RAM procesu |
|---|---:|---:|---:|---:|---:|
| Wyłączony zapis i odczyt | 354 ms | 20,636 s | 202 ms | 249 ms | 340 MiB |
| Tworzenie bazy | 343 ms | 18,490 s | 183 ms | 201 ms | 357 MiB |
| Gotowa baza po restarcie | 240 ms | 6,554 s | 63 ms | 77 ms | 367 MiB |

Przy ponownym otwarciu uzyskano 10 000 trafień. Baza zajęła ok. 1027 MiB.
W każdym przebiegu pozostało 200 miniatur w RAM. Dla porównania osobny test
2.3.2 na takim samym zestawie wzorców trwał 20,508 s.
Pomiary są pojedyncze, bez opróżniania pamięci plików Windows. W innej próbie
tworzenie bazy trwało 23,469 s. Nie zakładamy przyspieszenia pierwszego odczytu.

### Pomiary 2.4.1 – pamięć galerii

Porównanie z 2.4.0 na tych samych 10 000 plików w sześciu oddzielnych procesach Release.
Każda wersja utworzyła własną bazę. Obie odczytały 10 000 z 10 000 miniatur po restarcie.

| Tryb | Szczyt RAM 2.4.0 | Szczyt RAM 2.4.1 | Czas 2.4.0 | Czas 2.4.1 |
|---|---:|---:|---:|---:|
| Bez bazy | 336 MiB | 323 MiB | 26,487 s | 17,979 s |
| Tworzenie bazy | 357 MiB | 334 MiB | 22,175 s | 23,874 s |
| Gotowa baza | 363 MiB | 349 MiB | 7,528 s | 8,714 s |

W RAM pozostało 128 zamiast 200 miniatur. Pomiary czasu dotyczą pojedynczych
przebiegów bez czyszczenia systemowej pamięci plików. Przy gotowej bazie mediana
czasu kolejnej setki wzrosła z 76 do 78 ms. Pierwsze 100 zajęło 339 i 530 ms.
W ustawieniach można wybrać pracę z bazą na dysku lub tylko w RAM.

## 2.5.0 – Edytor

- 21a. Histogram i korekcja kolorów, próbnik RGB/HEX z kopiowaniem.
- 22. Wyostrzanie, rozmywanie, redukcja szumów, kadrowanie 1:1, 4:3, 16:9 i własne proporcje.
- 23. Tekst, znaki wodne z plików PNG/JPEG, prostokąt i elipsa z regulacją krycia. Bezstratne obracanie zgodnych JPEG przez GDI+.

## 2.6.0 – Metadane

24. Edycja daty, autora, opisu, praw autorskich i GPS w JPEG oraz PNG. Zapis kopii albo potwierdzona aktualizacja oryginału bez ponownej kompresji. Mapa offline z opcjonalnym przejściem do OpenStreetMap.

## 2.7.0 – Archiwa i dokumenty

25. Podgląd zdjęć w ZIP, RAR i 7Z bez ręcznego wypakowywania, w tym zdjęć w podkatalogach.
26. PDF z nawigacją między stronami, powiększaniem i dopasowaniem strony do okna.

## 2.7.1 – Drukowanie zdjęć

- Wspólny podgląd w galerii i edytorze, zapis PDF i wybór drukarki.
- Przesuwanie zaznaczenia między wydrukami bez przycinania oryginału.
- Do sprawdzenia na drukarce fizycznej pozostają marginesy i orientacja papieru.

## 2.8 – Personalizacja i pokaz slajdów

- Edycja kolorów motywów z podglądem i przywracaniem domyślnej palety.
- Powrót do etapu 17 po testach w praktyce. Losowanie bez powtórzeń, przejścia, pokaz zaznaczenia, nazwa i data zdjęcia, zmiana czasu w pełnym ekranie.

## 3.0 – Dystrybucja

28. Instalator aplikacji.
29. Automatyczne testy i budowanie wydań przez GitHub Actions.
30. Stabilizacja i wydanie.

## Pomysły bez terminu

- Wyszukiwanie po promptach i modelach AI oraz kopiowanie parametrów generowania.
- Obracanie z galerii i eksport do WebP.
- Inteligentne albumy na podstawie filtrów i grupowanie zdjęć według daty wykonania.
- Konfigurowalne skróty, podgląd obrazu ze schowka oraz tryb bezramkowy zawsze na wierzchu.

- Ustawianie tapety, wykrywanie uszkodzonych plików i opcjonalne wtyczki.
