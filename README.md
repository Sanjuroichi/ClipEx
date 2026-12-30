# ClipEx – Clipboard Extended

**Polski** | [English](README.en.md)

**Darmowy menedżer schowka dla Windows.**

Program w stylu ClipX. Działa w tle, pamięta teksty, obrazy i pliki, a sterujesz nim z klawiatury. Jest po polsku i po angielsku.

![Okno historii ClipEx](docs/okno-historii.png)

**Szybki start:** pobierz instalator z [najnowszego wydania](../../releases/latest), uruchom go i naciśnij `Ctrl+Shift+V`.
Jeśli używasz ClipX, najpierw go zamknij, bo oba programy mają te same skróty.

W ustawieniach jest 11 skórek: sześć kolorów i pięć z obrazkiem.

![Skórki ClipEx](docs/skorki.png)

## Jak powstał

Kod, instalator i dokumentację wygenerował **Claude** (Anthropic) w Claude Code, według pomysłu i wskazówek autora projektu.

## Co gdzie jest

| Miejsce | Zawartość |
|---|---|
| [docs/instrukcja.md](docs/instrukcja.md) | instrukcja dla użytkownika: instalacja, skróty, prywatność (także jako HTML) |
| [docs/dla-programisty.md](docs/dla-programisty.md) | budowa kodu, budowanie, wydawanie wersji, stan testów |
| [CHANGELOG.md](CHANGELOG.md) | historia zmian |
| [LICENCJA.txt](LICENCJA.txt) | licencja: darmowe używanie, prywatnie i w firmie |
| `src/` | kod programu (C#, WPF, .NET 10) |
| `instalator/` | kod instalatora i skrypt budujący |
| `wydanie/` | gotowy instalator (powstaje przy budowaniu, nie ma go w repozytorium) |
