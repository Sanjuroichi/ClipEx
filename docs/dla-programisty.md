# ClipEx – dla programisty

C#, WPF, .NET 10, bez zewnętrznych bibliotek. Instalator jest w C# na .NET Framework 4.8, wbudowanym w Windows.

## Pliki

| Plik | Rola |
|---|---|
| `src/App.xaml.cs` | start, jedna kopia programu, ikona przy zegarze, skróty globalne |
| `src/ClipboardService.cs` | nasłuch schowka, odczyt i wstawianie wpisów |
| `src/HistoryStore.cs` | historia, szyfrowanie DPAPI, cofanie, eksport i import |
| `src/Model.cs` | wpis, treść wpisu, ustawienia i ich wartości domyślne |
| `src/PopupWindow.xaml(.cs)` | okno historii i jego klawisze |
| `src/SettingsWindow.xaml(.cs)`, `src/EditorWindow.xaml(.cs)` | ustawienia, edycja wpisu |
| `src/Lang.cs` | język; `Lang.T("polski", "angielski")`, w XAML `{l:T 'polski', 'angielski'}` |
| `src/Native.cs`, `src/Hotkeys.cs`, `src/Theme.cs` | WinAPI, skróty, kolory |
| `instalator/Instalator.cs` | instalator; bez dołączonej paczki ten sam kod to `Odinstaluj.exe` |

## Budowanie

Wymaga .NET 10 SDK. Skrypt tworzy instalator w `wydanie/` i odświeża `docs/instrukcja.html`.

```powershell
powershell -ExecutionPolicy Bypass -File instalator\zbuduj.ps1
```

Nie włączaj `PublishSingleFile`: taka wersja zawieszała się przy starcie, przyczyny nie ustalono.

## Nowa wersja

1. Zmień numer w `src/ClipEx.csproj` i w `instalator/Instalator.cs` (dwa miejsca). Skrypt przerwie pracę, gdy się różnią.
2. Popraw nazwę pliku instalatora w `docs/instrukcja.md` i `docs/manual.en.md`.
3. Opisz zmiany w `CHANGELOG.md` i uruchom skrypt.

## Parametry programu

- `--dane <folder>` – osobny folder danych; przydatne w testach.
- `--przenies-z <folder>` – razem z `--dane`: przejmuje dane z podanego folderu, jeśli nowy jeszcze nie istnieje.
- `--zamknij` – zamyka działającą kopię po zapisaniu historii.

## Ważne decyzje

- Wpisy wstawiane przez ClipEx mają znacznik `Clipboard Viewer Ignore`, żeby nie dublowały się w innych menedżerach.
- Wklejanie następuje tylko wtedy, gdy wróciło okno, z którego otwarto historię.
- Deinstalator usuwa wyłącznie pliki z listy `pliki.txt`. Cudze pliki zostają.

## Przejście z Klipo

Do wersji 1.2.0 program nazywał się Klipo. Instalator zamyka i odinstalowuje Klipo, a ClipEx przy pierwszym starcie przenosi `%APPDATA%\Klipo` do `%APPDATA%\ClipEx`. Import nadal czyta pliki `.klipo`.

## Stan testów wersji 1.4.0

Testy skryptowe na Windows 10: okno, przypinanie, instalator i przejście z Klipo, program i instalator w obu językach. Także zapamiętywanie, eksport, import i autostart. Wklejanie do innego programu sprawdzono w wersji 1.0.0. Skrypty były jednorazowe i nie ma ich w projekcie.

Niesprawdzone: Windows 11, kilka monitorów o różnym skalowaniu, prawdziwe ponowne logowanie, otwieranie stron i wyszukiwarki, usuwanie historii przy odinstalowaniu.
