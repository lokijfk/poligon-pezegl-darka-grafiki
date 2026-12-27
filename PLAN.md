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

## 2.2 – Języki, edytor i formaty

21. Wielojęzyczność z plików TXT w UTF-8. Polski i angielski oraz automatyczne tłumaczenia testowe na ukraiński i japoński. Brakujące wpisy są wyświetlane po angielsku.
21a. Histogram i korekcja kolorów.
22. Wyostrzanie, rozmywanie i redukcja szumów.
23. Znaki wodne, tekst i proste elementy graficzne.
24. Edycja metadanych EXIF i wyświetlanie lokalizacji na mapie.
25. Rozszerzenie obsługi WebP, HEIC i RAW.

## 2.3 – Optymalizacja i dystrybucja

26. Trwała pamięć podręczna miniatur na dysku.
27. Optymalizacja zużycia pamięci i wydajności.
28. Instalator aplikacji.
29. Automatyczne testy i budowanie wydań przez GitHub Actions.
30. Przygotowanie kolejnego stabilnego wydania.
