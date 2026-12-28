## Poligon – Przeglądarka grafiki 2.2.1

Wydanie dla Windows x64. Wymaga [Microsoft .NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

### Nowości w 2.2.1

- **Kopiowanie i przenoszenie** pokazuje postęp i pozwala anulować lub cofnąć operację. Okno zamyka się 3 sekundy po sukcesie. W ustawieniach możesz zmienić próg liczby plików lub wyłączyć okno.
- Galeria zachowuje pozycję po transferze. Po przeciągnięciu zdjęcia na katalog w drzewie przechodzi do sąsiedniej miniatury.
- Pełny ekran odtwarza animowane GIF-y. Filtr domyślny obejmuje GIF, TIF i TIFF. Dla wielostronicowego TIFF wyświetlana jest pierwsza strona.
- Przy otwieraniu zdjęcia z innego programu Poligon uwzględnia ustawienia rolki i sortowania. Panel skojarzeń odczytuje także nowsze wpisy Windows.
- W **Ustawienia → Instalacja i aktualizacje → Poligon V1** możesz zaimportować ustawienia i osobno usunąć V1 wraz ze skrótami i rejestracją formatów. Najpierw wykonaj import, jeśli chcesz przenieść ustawienia.

Z wersji 2.2.0 możesz skorzystać z aktualizatora w programie.

### Aktualizacja z 2.1.2 i wcześniejszych wersji

**Pobierz ręcznie Poligon-V2.2.1-win-x64.zip z sekcji Assets i rozpakuj cały ZIP razem z katalogiem Languages.** Starszy aktualizator pomija pliki językowe.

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

Plik ZIP można sprawdzić w PowerShellu poleceniem `Get-FileHash .\Poligon-V2.2.1-win-x64.zip -Algorithm SHA256` i porównać wynik z plikiem `.sha256`.
