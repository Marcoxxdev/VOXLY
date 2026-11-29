# Changelog

Format: najnowsza wersja na górze. Sekcje: **Dodano**, **Zmieniono**, **Usunięto**, **Naprawiono**.

## [2.0.2]

### Dodano
- **Avatary na nakładce:** przy każdej osobie (mówiący, wejście i wyjście z serwera) widać jej avatar: gotowy, własny obraz albo kolorową literę. Mówiący ma zielone obramowanie.
- **Własne gry w opcji „Pokaż innym, w co gram":** przycisk *Dodaj własne gry...* otwiera plik `games.txt` (obok `settings.json`), w którym dopisujesz linie `nazwa_procesu=Nazwa gry`. Zmiany działają bez restartu, a własne wpisy mają pierwszeństwo przed wbudowaną listą.
- Do listy gier dodano Call of Duty 4: Modern Warfare (`iw3mp`, `iw3sp`), Metro: Last Light Redux (`MetroLL`) i Metro 2033 Redux (`metro`).

### Naprawiono
- Ostrzeżenie kompilatora CS0108 w `OverlayWindow.cs` (stała `Margin` przesłaniała pole okna).

## [2.0.0]

### Dodano
- **Nakładka w grach (overlay):** panel nad grami w wybranym rogu ekranu (lewy/prawy, górny/dolny). Pokazuje, kto aktualnie mówi, kto wszedł na serwer lub wyszedł oraz (opcjonalnie) opóźnienie. Nie przechwytuje myszki ani klawiatury, pojawia się na monitorze z aktywnym oknem i znika po rozłączeniu. Ustawienia → *Nakładka w grach* (włącznik, róg, ping, podgląd).
- Plik `CHANGELOG.md`.

### Usunięto
- Zakładka **Użytkownicy** (jej funkcję pełni lista kanałów oraz, dla Admina, strona *Klienci*).

### Zmieniono
- Wersja podniesiona do 2.0.0 (klient, serwer, instalator).

> Wcześniejsze wersje (do 1.10.0) nie mają wpisów w tym pliku.
