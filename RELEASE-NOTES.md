## Poligon – Przeglądarka grafiki 2.1.1

Wydanie dla Windows x64. Wymaga [Microsoft .NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

### Jak uruchomić

Pobierz **Poligon-V2.1.1-win-x64.zip** z sekcji Assets, rozpakuj całość i uruchom **poligon przeglądarka grafiki V2.exe**. Aby zaktualizować instalację, zamknij poprzednią kopię, uruchom rozpakowany pakiet z osobnego katalogu i przejdź do **Ustawienia → Instalacja i aktualizacje**.

Wybierz **Aktualizuj z katalogu**, aby zaktualizować instalację w profilu.

### Poprawki w 2.1.1

- Starsze kompilacje aktualizatora znów mogą otworzyć pakiet. ZIP zawiera dodatkową bibliotekę Gong wyłącznie dla zgodności.
- Przycisk **Pobierz i sprawdź** kontroluje również kompletność pakietu. Błędy są wyróżnione na czerwono.
- Jeśli masz już pobraną wersję 2.1.0, kliknij **Sprawdź teraz** i pobierz wersję 2.1.1.

### Nowości w 2.1.0

- Porównywanie dwóch zdjęć obok siebie i wyszukiwanie wizualnie podobnych zdjęć.
- Szybki dostęp do biblioteki i ostatnich wyszukiwań w drzewie katalogów.
- Kopie biblioteki i naprawa powiązań po przeniesieniu zdjęć. **Kopia biblioteki nie zawiera zdjęć.** Oryginały zabezpiecz osobno.
- Dane AI w plikach PNG z AUTOMATIC1111 i ComfyUI. We właściwościach możesz odczytać i skopiować prompty, parametry oraz JSON.
- Wybór działania rolki na pełnym ekranie, skracanie podpisów miniatur i kremowy motyw jasny.
- Dyskretne powiadomienia o nowych wydaniach. Możesz wyłączyć sprawdzanie przy starcie w ustawieniach. Samodzielnie decydujesz o pobraniu i uruchomieniu aktualizacji.

### Ważne informacje

Biblioteka jest zapisywana w `%LOCALAPPDATA%\Poligon\GrafikaV2\biblioteka.json`. Przenoszenie zdjęć poza programem może zerwać powiązania. Eksport zachowuje opcjonalne dane EXIF, w tym GPS. Odznacz tę opcję przed udostępnieniem kopii, jeśli chcesz usunąć dane lokalizacyjne.

Plik ZIP można sprawdzić w PowerShellu poleceniem `Get-FileHash .\Poligon-V2.1.1-win-x64.zip -Algorithm SHA256` i porównać wynik z plikiem `.sha256`.
