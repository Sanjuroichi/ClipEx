# ClipEx – instrukcja

ClipEx (Clipboard Extended) pamięta wszystko, co kopiujesz, i pozwala to wkleić ponownie. Działa w tle, a jego ikona jest przy zegarze. Program jest po polsku, gdy Windows jest po polsku, a w innym wypadku po angielsku. Język zmienisz w ustawieniach.

## Instalacja

Uruchom instalator, zaakceptuj licencję i kliknij „Zainstaluj”. Program działa na 64-bitowym Windows 10 i 11. Nie potrzebuje uprawnień administratora ani osobno instalowanego .NET.

- **Ostrzeżenie SmartScreen:** instalator nie ma podpisu cyfrowego, więc Windows może ostrzec. Dalej prowadzi „Więcej informacji” → „Uruchom mimo to”.
- **ClipX:** zamknij go i wyłącz jego autostart. Oba programy używają tych samych skrótów.
- **Aktualizacja:** uruchom nowszy instalator. Historia i ustawienia zostają.
- **Przejście z Klipo:** to poprzednia nazwa programu. Instalator sam ją usunie, a ClipEx przejmie historię, ustawienia i autostart.
- **Usuwanie:** Ustawienia Windows → Aplikacje → ClipEx. Historia zostaje na dysku, chyba że zaznaczysz jej usunięcie.

## Skróty globalne

Działają w każdym programie. Zmienisz je w ustawieniach.

| Skrót | Działanie |
|---|---|
| `Ctrl+Shift+V` albo klawisz pod Esc (odwrócony apostrof) | pokaż historię |
| `Ctrl+Shift+F3` | szukaj w historii |
| `Ctrl+Shift+Insert` | wklej bieżący schowek bez formatowania |
| `Ctrl+Shift+G` | szukaj tekstu ze schowka w internecie |
| `Ctrl+Shift+N` | otwórz adres strony ze schowka |
| do ustawienia | wklej przedostatni wpis; wklej i usuń (stos); wklej całą historię; wklej wpis o numerze |

- Klawisza pod Esc nie wpiszesz w innych programach, dopóki jest skrótem ClipEx.
- `Ctrl+Shift+N` przestaje tworzyć folder w Eksploratorze i otwierać okno incognito w Chrome.

## W oknie historii

| Klawisz | Działanie |
|---|---|
| `1`–`9`, `0` | wklej wpis o tym numerze |
| litery | szukaj; wielkość liter i polskie znaki nie mają znaczenia |
| `Ctrl+F` lub `/` | szukaj frazy zaczynającej się cyfrą |
| `Alt+1`–`9`, `0` | wklej numer w trakcie szukania |
| `Enter` | wklej |
| `Shift+Enter` | wklej bez formatowania |
| `Ctrl+Enter` | tylko skopiuj |
| `Shift+↑↓` | zaznacz kilka wpisów i wklej je razem |
| `Tab` | następna zakładka: wszystko, tekst, obrazy, pliki, stałe |
| `Ctrl+P` | przypnij wpis jako stały albo odepnij |
| `Ctrl+N` | nowy wpis stały |
| `F2` | edytuj treść i nazwę |
| `Delete`, `Ctrl+Z` | usuń, przywróć |
| `Ctrl+O` | otwórz stronę lub folder pliku |
| `F3` | pokaż lub ukryj podgląd |
| `F1` | lista skrótów |

Pinezka po prawej stronie wpisu działa po kliknięciu myszą. Pionowa oznacza „przypnij”, pozioma – że wpis jest już stały, a kliknięcie go odepnie.

Okno zaczyna od drugiego wpisu, bo pierwszy i tak wkleja zwykłe `Ctrl+V`. Zmienisz to w ustawieniach.

## Menu ikony przy zegarze

Lewy przycisk pokazuje historię. Prawy otwiera menu: wstrzymanie zapamiętywania, eksport, import, czyszczenie historii i ustawienia.

## Skórki

Wybierzesz je w ustawieniach, na samej górze. Zmiana działa po zapisaniu, bez ponownego uruchamiania.

- **Kolory:** morska, niebieska, fioletowa, malinowa, pomarańczowa i grafitowa. Każda ma wersję jasną i ciemną, domyślnie taką jak w Windows.
- **Z obrazkiem:** nocna, Matrix, szybkie auta, sushi i anime. Mają rysunek u góry okna historii i własną jasność.

## Prywatność

- Dane leżą w `%APPDATA%\ClipEx`, zaszyfrowane kluczem Twojego konta Windows. Program niczego nie wysyła.
- Treści oznaczone przez menedżery haseł jako poufne są pomijane. Listę pomijanych programów zmienisz w ustawieniach.
- Plik z eksportu **nie jest szyfrowany**.

## Ograniczenia

- Windows nie pozwala wklejać do programów uruchomionych jako administrator. Wpis trafia wtedy do schowka i trzeba nacisnąć `Ctrl+V`.
- Nie każdy program podaje pozycję kursora tekstu. Wtedy okno otwiera się przy myszy.

## Dla administratora

Instalacja cicha: `ClipEx-1.5.0-instalator.exe /S`. Dodatkowe opcje to `/AUTOSTART`, `/PULPIT`, `/LANG=pl` lub `/LANG=en` i `"/D=C:\folder"`. Użycie `/S` oznacza zgodę na licencję.

## O programie

ClipEx został wygenerowany przez Claude (Anthropic) według pomysłu i wskazówek autora projektu.
