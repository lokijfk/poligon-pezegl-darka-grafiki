## Poligon – Przeglądarka grafiki 2.1.2

Wydanie dla Windows x64. Wymaga [Microsoft .NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

### Jak uruchomić

Pobierz **Poligon-V2.1.2-win-x64.zip** z sekcji Assets, rozpakuj całość i uruchom **poligon przeglądarka grafiki V2.exe**. Aby zaktualizować instalację, zamknij poprzednią kopię, uruchom rozpakowany pakiet z osobnego katalogu i przejdź do **Ustawienia → Instalacja i aktualizacje**.

Wybierz **Aktualizuj z katalogu**, aby zaktualizować instalację w profilu.

### Zmiany w 2.1.2

- Właściwości PNG pokazują prompt negatywny obok głównego. Możesz skopiować każdy z nich osobno lub wybrać jeden na całą szerokość.
- Przeciągnij uchwyt nad listą pól albo kliknij **↕**, żeby zmienić wysokość podglądu w galerii i na pełnym ekranie.
- Czytnik rozpoznaje więcej wariantów zapisu promptu negatywnego, w tym pośrednie połączenia w ComfyUI.
- Program zapamiętuje w INI, czy przycisk właściwości EXIF i AI ma być widoczny.

Pakiet nie zawiera biblioteki Gong. Jeżeli starszy aktualizator zgłasza niepełny pakiet, pobierz ZIP ręcznie i wykonaj powyższe kroki.

### Ważne informacje

Biblioteka jest zapisywana w `%LOCALAPPDATA%\Poligon\GrafikaV2\biblioteka.json`. Przenoszenie zdjęć poza programem może zerwać powiązania. Eksport zachowuje opcjonalne dane EXIF, w tym GPS. Odznacz tę opcję przed udostępnieniem kopii, jeśli chcesz usunąć dane lokalizacyjne.

Plik ZIP można sprawdzić w PowerShellu poleceniem `Get-FileHash .\Poligon-V2.1.2-win-x64.zip -Algorithm SHA256` i porównać wynik z plikiem `.sha256`.
