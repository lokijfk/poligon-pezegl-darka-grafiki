## Poligon – Przeglądarka grafiki 2.0.0

Wydanie dla Windows x64. Wymaga [Microsoft .NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

### Jak uruchomić

Pobierz **Poligon-V2.0.0-win-x64.zip** z sekcji Assets, rozpakuj całość i uruchom **poligon przeglądarka grafiki V2.exe**. Aby zaktualizować instalację, zamknij poprzednią kopię, uruchom rozpakowany pakiet z osobnego katalogu i przejdź do **Ustawienia → Instalacja i aktualizacje**.

### Co zawiera V2

- Galerię z doładowywaniem miniatur, pełny ekran i obsługę orientacji EXIF.
- Edytor z kadrowaniem, zmianą rozmiaru, korektą jasności i kontrastu, sepią i historią zmian.
- Wyszukiwanie w podkatalogach, filtrowanie i grupowanie duplikatów.
- Ulubione, oceny, tagi i wirtualne albumy bez kopiowania zdjęć.
- Grupową zmianę nazw i eksport do PNG lub JPEG z podglądem, postępem i anulowaniem.
- Jasny i ciemny motyw, także na belce okna operacji grupowych.
- Kontrolę kompletności instalacji oraz lokalny dziennik błędów.

### Ważne informacje

Biblioteka jest zapisywana w `%LOCALAPPDATA%\Poligon\GrafikaV2\biblioteka.json`. Przenoszenie zdjęć poza programem może zerwać powiązania. Eksport zachowuje opcjonalne dane EXIF, w tym GPS. Odznacz tę opcję przed udostępnieniem kopii, jeśli chcesz usunąć dane lokalizacyjne.

Plik ZIP można sprawdzić w PowerShellu poleceniem `Get-FileHash .\Poligon-V2.0.0-win-x64.zip -Algorithm SHA256` i porównać wynik z plikiem `.sha256`.
