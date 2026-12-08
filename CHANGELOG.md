# Changelog

Format: najnowsza wersja na górze. Sekcje: **Dodano**, **Zmieniono**, **Usunięto**, **Naprawiono**.

## [2.6.1]

### Dodano
- **Własne dźwięki powiadomień** (wbudowane w program, 14 zdarzeń):
  - `welcome`: Ty wchodzisz na serwer,
  - `user_joined` / `user_left`: użytkownik wchodzi na Twój kanał lub z niego wychodzi,
  - `admin_joined` / `admin_left`: to samo dla Admina i Channel Admina,
  - `channel_switched`, `channel_created`, `channel_moved`, `channel_deleted`: słyszy tylko osoba, która to zrobiła,
  - `connection_lost` / `connected`: ktoś utracił połączenie lub wrócił po jego utracie (słyszą wszyscy na serwerze),
  - `high_ping`: Twój ping przekroczył ustawiony próg (jeden sygnał na przekroczenie, najwyżej co 30 s; ponowne uzbrojenie po spadku poniżej 80% progu),
  - `rank_assigned` / `rank_removed`: tylko osoba, której dodano lub odebrano rangę.
- **Zastępowanie dźwięków własnymi plikami:** Ustawienia → *Folder z własnymi dźwiękami...* otwiera `sounds` obok `settings.json`. Plik `.wav` lub `.mp3` o nazwie zdarzenia (np. `welcome.wav`) zastępuje dźwięk wbudowany, bez restartu. Lista nazw jest w `README.txt` w tym folderze.
- **Próg ostrzeżenia o wysokim pingu** wpisywany w Ustawieniach (w ms, domyślnie **100**, 0 = wyłączone).
- **Głośność dźwięków powiadomień:** osobny suwak w Ustawieniach (domyślnie 20%), mnożony przez głośność główną. Po puszczeniu suwaka gra przykładowy dźwięk.
- **Powiększenie awatara po najechaniu myszką** w oknie wyboru awatara (animowane, ok. 1,8x), żeby lepiej widzieć szczegóły.
- **Serwer:** nowy komunikat `UserEvent` (utrata połączenia i powrót klienta). Starsze serwery go nie wysyłają, a starsze klienty go ignorują (ze starym serwerem nie zagrają `connection_lost` i `connected` dla innych osób).

### Zmieniono
- Dźwięki wejścia i wyjścia z kanału zależą od rangi osoby (Admin i Channel Admin mają własne).
- Dźwięk utraty własnego połączenia to teraz `connection_lost`, a powrót po automatycznym ponownym połączeniu: `connected`.

## [2.0.5]

### Dodano
- **Avatary na nakładce:** przy każdej osobie (mówiący, wejście i wyjście z serwera) widać jej avatar: gotowy, własny obraz albo kolorową literę. Mówiący ma zielone obramowanie.
- **Własne gry w opcji „Pokaż innym, w co gram":** przycisk *Dodaj własne gry...* otwiera plik `games.txt` (obok `settings.json`), w którym dopisujesz linie `nazwa_procesu=Nazwa gry`. Zmiany działają bez restartu, a własne wpisy mają pierwszeństwo przed wbudowaną listą.
- **Lista osób online po najechaniu na serwer** w oknie łączenia (tylko tam, nie w zakładce Serwery): podpowiedź z nickami osób, które są teraz na serwerze, odświeżana razem z liczbą online. Serwer wysyła nicki tylko gdy `PublicUserList` w `config.json` ma wartość `true` (domyślnie) i serwer nie ma hasła wejścia. **Żeby lista działała, serwer też trzeba zaktualizować**; ze starszym serwerem zobaczysz tylko liczbę osób.
- Wbudowana lista gier rozszerzona z 68 do ok. 224 gier (m.in. Call of Duty 4, Metro Redux, Battlefield, Resident Evil, Assassin's Creed, Far Cry, gry strategiczne, survivalowe, indie i MMO).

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
