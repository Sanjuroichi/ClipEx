# Historia zmian

Najnowsza wersja jest na górze. Numeracja: główna.funkcje.poprawki.

## 1.5.0 – 2026-12-30

### Dodane
- Skórki w ustawieniach. Kolory: morska, niebieska, fioletowa, malinowa, pomarańczowa i grafitowa, każda jasna i ciemna. Z obrazkiem: nocna, Matrix, szybkie auta, sushi i anime.

### Zmienione
- Wygląd jest teraz na górze ustawień.
- Szary tekst w skórce morskiej ma trochę większy kontrast.

## 1.4.1 – 2026-12-30

### Zmienione
- Nowe okno instalatora i odinstalowania w kolorach programu, jasne albo ciemne jak w Windows, z paskiem postępu.

### Poprawione
- Okno instalatora ucinało tekst i przyciski z prawej strony. Teraz układ dopasowuje się do rozmiaru okna, a przyciski są zawsze widoczne.

## 1.4.0 – 2026-12-30

### Dodane
- Angielska wersja programu i instalatora. Język jest dobierany do Windows, a w ustawieniach można go zmienić bez ponownego uruchamiania.
- Angielska instrukcja i licencja, także w folderze programu.
- Parametry instalatora: `/LANG=pl`, `/LANG=en` i `/DESKTOP` (to samo co `/PULPIT`).

## 1.3.0 – 2026-12-30

### Zmienione
- Nowa nazwa: **ClipEx – Clipboard Extended**. Wcześniej program nazywał się Klipo.
- Eksport zapisuje pliki `.clipex`. Import nadal czyta też `.klipo`.

### Dodane
- Informacja, że program wygenerował Claude (Anthropic).
- Automatyczne przejście z Klipo: instalator usuwa starą wersję, a historia, ustawienia, autostart i skrót na pulpicie zostają.

## 1.2.0 – 2026-12-30

### Dodane
- Klikalna pinezka przy każdym wpisie: pionowa przypina, pozioma oznacza wpis stały i go odpina.

### Zmienione
- Po instalacji przyciski nazywają się „Uruchom” i „Zamknij”.

### Poprawione
- Lista nie przewija się po przypięciu lub usunięciu wpisu.

## 1.1.0 – 2026-12-30

### Dodane
- Instalator dla jednego użytkownika, bez uprawnień administratora i z własnym .NET. Obsługuje aktualizację, tryb cichy i odinstalowanie.
- Licencja: darmowe używanie, prywatnie i w firmie.
- Parametr `--zamknij`, którym instalator bezpiecznie zamyka działający program.
- Instrukcja użytkownika i dokumentacja dla programisty.

### Zmienione
- Skrót „wklej bez formatowania” to teraz `Ctrl+Shift+Insert`. Poprzedni, `Ctrl+Win+V`, jest zajęty przez Windows.

### Poprawione
- Import sprawdza cały plik przed wczytaniem. Uszkodzony plik nie zostawia już części wpisów.

## 1.0.0 – 2026-12-30

### Dodane
- Historia tekstów, obrazów i plików, zachowywana po restarcie i zaszyfrowana na dysku.
- Okno historii: wybór cyfrą, szukanie bez polskich znaków, podgląd, zakładki, zaznaczanie kilku wpisów.
- Wpisy stałe, edycja, usuwanie z cofaniem.
- Skróty globalne znane z ClipX, w tym stos, przedostatni wpis, cała historia i wpis o numerze.
- Pomijanie treści oznaczonych przez menedżery haseł i wybranych programów.
- Eksport i import historii, autostart, motyw jasny i ciemny.
