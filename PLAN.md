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

## 2.3.0 – Formaty graficzne (etap 25, w toku)

- Wspólny odczyt miniatur i podglądu, rozpoznawanie zawartości, konwersja do JPEG i PNG bez nadpisywania nietypowych oryginałów.
- HEIC/HEIF, AVIF, WebP, JFIF/JPE, ICO/CUR, SVG, TGA, PSD (kompozycja), JXL, DDS, HDR, EXR, PCX, PPM/PGM/PBM, QOI.
- RAW z aparatów (CR2, CR3, NEF, ARW, DNG, ORF, RAF, RW2). Zweryfikować zgodność z różnymi modelami.
- Animacje WebP i APNG, strony TIFF. W ustawieniach pokazać możliwości dekoderów, źródła instalacji i widoczność rozszerzeń.
- Sprawdzić ograniczenia pamięci, uszkodzone obrazy, licencje i aktualizację z 2.2.2 przed publikacją.
- Instalacja w profilu z dyskretną podpowiedzią przy pierwszym uruchomieniu, wyborem katalogu, skrótu i skojarzeń. Migracja dotychczasowej instalacji V2 z zachowaniem kopii.

## 2.4 – Wydajność

26. Trwała pamięć podręczna miniatur na dysku z limitem i czyszczeniem.
27. Pomiary pamięci i optymalizacja dużych galerii.

## 2.5 – Edytor

- 21a. Histogram i korekcja kolorów, próbnik RGB/HEX z kopiowaniem.
- 22. Wyostrzanie, rozmywanie, redukcja szumów, kadrowanie 1:1, 4:3, 16:9 i własne proporcje.
- 23. Znaki wodne, tekst, elementy graficzne. Bezstratne obracanie JPEG tam, gdzie to możliwe.

## 2.6 – Metadane

24. Edycja EXIF i lokalizacja na mapie.

## 2.7 – Archiwa i dokumenty

- Podgląd zdjęć w ZIP, RAR i 7Z bez ręcznego wypakowywania.
- PDF z nawigacją między stronami.

## 2.8 – Personalizacja i pokaz slajdów

- Edycja kolorów motywów i zapamiętywanie ostatniego zdjęcia osobno dla każdego katalogu.
- Powrót do etapu 17 po testach w praktyce. Losowanie bez powtórzeń, przejścia, pokaz zaznaczenia, nazwa i data zdjęcia, zmiana czasu w pełnym ekranie.

## 3.0 – Dystrybucja

28. Instalator aplikacji.
29. Automatyczne testy i budowanie wydań przez GitHub Actions.
30. Stabilizacja i wydanie.

## Pomysły bez terminu

- Ustawianie tapety, drukowanie z podglądem, wykrywanie uszkodzonych plików i opcjonalne wtyczki.
