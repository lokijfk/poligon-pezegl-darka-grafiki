## Poligon – Przeglądarka grafiki 2.3.2

Wydanie dla Windows x64. Wymaga [Microsoft .NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

### Nowości w 2.3.2

- Rozszerzenia są podzielone na pięć grup. Możesz zaznaczyć całą grupę lub wybrać pojedyncze formaty.
- Po rejestracji kliknij **Wybierz…** przy rozszerzeniu i potwierdź wybór Poligonu w Windows. Jeśli bezpośredni wybór jest niedostępny, otworzą się ustawienia systemowe.
- **Napraw skojarzenia** przywraca wpisy i ikony zarejestrowanych formatów, zachowując domyślne aplikacje użytkownika.
- Nowe ikony zawierają logo programu i rozszerzenie pliku. Starsze skojarzenia mogą nadal pokazywać wspólną ikonę. ICO i CUR zachowują własny podgląd.

Aktualizator 2.2.x pomija nowe dekodery. Przy przejściu na 2.3.2 program może poprosić o ponowne pobranie pełnej paczki. Możesz również rozpakować cały ZIP ręcznie.

### Aktualizacja z 2.1.2 i wcześniejszych wersji

**Pobierz ręcznie Poligon-V2.3.2-win-x64.zip z sekcji Assets i rozpakuj cały ZIP razem z katalogiem Languages.** Starszy aktualizator pomija pliki językowe.

Zamknij poprzednią wersję. Uruchom **poligon przeglądarka grafiki V2.exe** z rozpakowanego folderu. Jeśli korzystasz z instalacji w profilu, wybierz **Ustawienia → Instalacja i aktualizacje → Aktualizuj z katalogu**.

### Języki

- W **Ustawienia → Język aplikacji** wybierzesz polski, angielski, ukraiński lub japoński bez restartu. Program zapamięta wybór.
- **Ukraiński i japoński to automatycznie wygenerowane tłumaczenia testowe.** Mogą zawierać błędy językowe.
- Możesz edytować tłumaczenia i dodawać własne języki w plikach TXT w kodowaniu UTF-8. W ustawieniach otwórz katalog języków i skopiuj Template.txt pod nową nazwą. Brakujące wpisy pojawią się po angielsku.
- Instalator i aktualizator obsługują katalog Languages. Własne pliki użytkownika pozostają poza katalogiem instalacji.

**Potrzebujesz innego języka?** [Napisz w GitHub Issues](https://github.com/lokijfk/poligon-pezegl-darka-grafiki/issues/new) i podaj jego nazwę. Dodam zgłoszone języki w kolejnych wydaniach. Te tłumaczenia również będą tworzone automatycznie.

Need another language? [Open a GitHub issue](https://github.com/lokijfk/poligon-pezegl-darka-grafiki/issues/new) with the language name. Requested languages will be added in future releases using machine translation. Ukrainian and Japanese are experimental machine translations.

### Ważne informacje

Biblioteka jest zapisywana w `%LOCALAPPDATA%\Poligon\GrafikaV2\biblioteka.json`. Przenoszenie zdjęć poza programem może zerwać powiązania. Eksport zachowuje opcjonalne dane EXIF, w tym GPS. Odznacz tę opcję przed udostępnieniem kopii, jeśli chcesz usunąć dane lokalizacyjne.

Plik ZIP można sprawdzić w PowerShellu poleceniem `Get-FileHash .\Poligon-V2.3.2-win-x64.zip -Algorithm SHA256` i porównać wynik z plikiem `.sha256`.
