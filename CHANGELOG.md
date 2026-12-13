# Changelog

Format: najnowsza wersja na górze. Sekcje: **Dodano**, **Zmieniono**, **Usunięto**, **Naprawiono**.

## [2.7.2]

### Usunięto
- **Stary panel JS** (folder `Panel/`, strona wbudowana w serwer): zastąpił go Voxly Web (PHP, folder `Web/`). Z serwera zniknęły też klasa `WebAssets`, zasoby wbudowane w `VoxlyServer` i serwowanie strony pod `/`. Pod adresem API pod `/` zostaje krótki tekst informacyjny, a pozostałe ścieżki poza `/api/` dają 404.
- **Nagłówki CORS** w API panelu (były potrzebne tylko starej stronie wołającej API z przeglądarki). Voxly Web łączy się z API po stronie serwera, więc inne strony w internecie nie mogą już wołać API z przeglądarki użytkownika.

### Zmieniono
- Instalator Linux nie dołącza już folderu `Panel/`; opcja `--web PORT` włącza samo API panelu i podaje, jak połączyć z nim Voxly Web.
- API panelu (`/api/...`), `WebPanelPort`, `WebPanelBind` i `WebPanelPassword` działają jak w 2.7.1, bez zmian dla Voxly Web.

## [2.7.1]

### Dodano
- **Voxly Web 1.0.0 (folder `Web/`):** panel administracyjny w PHP 8.3 na bazie wyglądu Maras TS3 Panel (MIT), w niebieskim motywie Voxly. Działa po stronie serwera WWW: PHP łączy się z panelem serwera Voxly (`http://127.0.0.1:PORT`), więc przeglądarka rozmawia tylko z Apache/nginx przez zwykły HTTPS, bez `ProxyPass` i bez problemów z mieszaniem HTTP/HTTPS. Moduły: przegląd z drzewem na żywo, klienci (online i cały rejestr), kanały, rangi, bany, dziennik, ustawienia. Polski i angielski. Wbudowany panel JS z `Panel/` działa jak dotąd.
- **API panelu:** `GET /api/users` zwraca też `clientId` (numer w rejestrze klientów), dzięki czemu ban i zmiana rangi są dostępne bezpośrednio z listy osób online.

## [2.7.0]

### Dodano
- **Panel WWW serwera (Voxly Panel 1.0.0):** zarządzanie serwerem z przeglądarki: kanały, użytkownicy online, klienci (rangi, ban), własne rangi z uprawnieniami, dziennik zdarzeń i ustawienia serwera. Wbudowany w `VoxlyServer`, domyślnie wyłączony. Włączasz go w `config.json` (`WebPanelPort`, `WebPanelBind`, `WebPanelPassword` od 8 znaków) albo instalatorem Linux: `--web PORT`. Słucha domyślnie tylko na `127.0.0.1`, logowanie hasłem panelu z blokadą IP po 5 błędnych próbach, sesje 8 h. Zmiany z panelu trafiają do logu serwera. Ta sama strona (folder `Panel/`) działa też samodzielnie na hostingu statycznym i obsługuje wiele serwerów.
- **Instalator Linux:** opcja `--web PORT` (włącza panel, generuje hasło panelu i dopisuje pola do starego `config.json`).

### Zmieniono
- Wspólna logika serwera (usuwanie i przesuwanie kanałów, zapis i usuwanie rang) jest współdzielona przez klienta głosowego i panel WWW.
- Stary `config.json` dostaje przy starcie nowe pola panelu (panel zostaje wyłączony).

## [2.6.8]

### Dodano
- **Usuwanie dziennika zdarzeń:** w Panelu administratora pod dziennikiem jest przycisk *Usuń dziennik zdarzeń* (tylko dla Admina). Przed usunięciem pojawia się pytanie o zatwierdzenie; po potwierdzeniu serwer kasuje wpisy (`journal.json`), a otwarte dzienniki od razu się czyszczą. **Wymaga zaktualizowanego serwera.**

### Zmieniono
- **Etykieta przy nickach:** `Online od: 14:32 (01:25)`, czyli godzina wejścia i w nawiasie czas trwania sesji w formacie GG:MM.
- **Opis kanału:** limit podwojony, do 1000 znaków (pole w oknie edycji jest wyższe). **Wymaga zaktualizowanego serwera** (starszy serwer przytnie opis do 500 znaków).

### Naprawiono
- **Głośność radia:** zmiana działa natychmiast (wcześniej czekała na zegar płynnego ściszania), kółko myszy reaguje na całym bloku suwaka radia (z ikoną i napisem), a suwaki radia mają własną flagę synchronizacji, więc ruchy nie są gubione.

## [2.6.7]

### Zmieniono
- **Lista kanałów:** blok z użytkownikami jest przezroczysty, tło ma tylko nagłówek z nazwą kanału.

### Naprawiono
- **Powrót na ostatni kanał po utracie połączenia:** wcześniej, gdy ostatnim kanałem było Lobby, klient przenosił użytkownika na kanał domyślny. Teraz po utracie połączenia (do 5 minut, ten sam serwer) zawsze wraca na ostatni kanał, także Lobby. Dotyczy to też ręcznego ponownego połączenia, gdy automatyczne łączenie jest wyłączone albo zostało anulowane. Klient pamięta w pamięci hasło kanału, na który wszedł, więc wraca także na kanał z hasłem, nawet gdy serwer był restartowany. Kanał domyślny jest używany tylko przy zwykłym wejściu na serwer.
- **Zawieszenie na kilka sekund przy wychodzeniu z kanału z radiem:** zatrzymanie radia czekało na wątku interfejsu na zamknięcie połączenia ze strumieniem. Teraz radio milknie od razu, a strumień jest zamykany w tle.

## [2.6.6]

### Dodano
- **Opis kanału:** w oknie edycji i tworzenia kanału jest pole *Opis kanału* (do 500 znaków, wiele linii). Kanał z opisem ma ikonę informacji na samym końcu nagłówka (po prawej stronie); kliknięcie jej pokazuje opis w okienku, bez wchodzenia na kanał. Opis może edytować każdy, kto może edytować kanał (Admin, ranga z zarządzaniem kanałami, Channel Admin tego kanału). Opis można zaznaczyć myszką i skopiować (Ctrl+C, menu prawego przycisku lub przycisk *Kopiuj*), każdy użytkownik. Opisy zapisują się w `channels.json` serwera. **Wymaga zaktualizowanego serwera.**

### Zmieniono
- **Etykiety przy nickach:** ping jest opisany jako `Ping: 23 ms`, a godzina wejścia jako `Online od: 14:32`.

## [2.6.5]

### Dodano
- **Wiele stacji w playliście radia:** gdy playlista `.m3u` / `.pls` wpisana przez admina zawiera kilka stacji, serwer wczytuje całą listę (nazwy z `#EXTINF` lub `TitleN`), a obok RDS pokazuje numer stacji, np. `RDS ♪ [2/5] Radio X – Artysta – Tytuł`. **Admin (lub ranga z uprawnieniem *Ustawienia serwera*) zmienia stację kółkiem myszy po najechaniu na RDS** (w dół: następna, w górę: poprzednia, z zawijaniem). Zmiana jest **wspólna dla wszystkich** na kanale z radiem i zapamiętana na serwerze (`RadioIndex` w `config.json`). Pozostali nie zmieniają stacji, a kółko nad RDS przewija im listę jak zwykle. RDS odczytuje teraz serwer dla aktualnie wybranej stacji. **Wymaga zaktualizowanego serwera.**

## [2.6.4]

### Dodano
- **Ping i godzina wejścia przy nickach, widoczne dla wszystkich:** na samym końcu wiersza użytkownika (za rangą i pozostałymi oznaczeniami) pokazuje się ping oraz godzina, od której jest online (np. `od 14:32`, a gdy wszedł wcześniej niż dziś: `od 12.12 14:32`). Kolor pingu zmienia się płynnie wraz ze wzrostem: zielony do 30 ms, pomarańczowy około 130 ms, czerwony od 260 ms. Dane wysyła serwer co ok. 3 s. Można je wyłączyć w Ustawieniach (*Pokazuj ping i godzinę wejścia przy nickach*). **Wymaga zaktualizowanego serwera.**
- **Powrót na ostatni kanał po utracie połączenia:** po automatycznym ponownym połączeniu użytkownik wraca na kanał, na którym był (także z hasłem, jeśli utrata połączenia trwała krócej niż 5 minut), a nie na domyślny. Serwer przywraca kanał od razu, bez przejścia przez Lobby; klient robi to samo jako zapas dla starszych serwerów.
- **Aktualizacja wszystkich serwerów na Linuksie naraz:** `sudo bash voxly-server-install.sh --update-all` buduje serwer jeden raz i aktualizuje każdą zainstalowaną instancję (`/opt/voxly-PORT`), zachowując konfiguracje, kanały i rangi. Na końcu wypisuje, które porty się udały, a przy problemie kończy się kodem 1.
- **Głośność radia przy głośności głównej:** gdy jesteś na kanale z radiem, obok suwaka głośności głównej pojawia się suwak głośności radia (0–100%, kółko myszy zmienia o 5%). Na innych kanałach jest ukryty. To ta sama wartość co w Ustawieniach.

## [2.6.3]

### Dodano
- **Rozmowa prywatna na czerwono:** podczas rozmowy prywatnej 1:1 podświetlenie mówiącego (obwódka awatara i nick) jest czerwone (`#FF0000`), a nie zielone, dla Ciebie i rozmówcy. Na overlayu rozmowa prywatna jest widoczna tylko u rozmówców (też na czerwono), bo głos idzie wyłącznie do nich i inni użytkownicy nie dostają informacji, że ktoś mówi.

### Naprawiono
- **Kasowanie echa przebudowane (koniec trzasków):** wcześniejszy filtr rozbiegał się, gdy mówiłeś w tym samym czasie co rozmówca: wynik był wtedy kilkanaście dB głośniejszy niż mikrofon i pojawiały się trzaski co blok (ok. 93 razy na sekundę). Teraz działają dwa filtry: szybki „cień” i główny, który dostaje wagi tylko wtedy, gdy cień jest wyraźnie lepszy; rozbiegnięty cień jest cofany. W symulacji na sztucznym echu wynik prawie nigdy nie jest gorszy od mikrofonu (wcześniej 17 z 27 sekund było gorszych), a tłumienie echa po rozmowie obu stron wraca do ok. 15 dB.
- **Radio we wspólnym mikserze audio:** radio gra teraz tym samym torem co głosy rozmówców (zamiast osobnego urządzenia wyjściowego), więc kasowanie echa widzi je w sygnale odniesienia i nie przepuszcza radia z głośników do Twojego mikrofonu. Głośność główna i wyciszenie (deafen) działają na radio tak samo jak na głosy.

## [2.6.2]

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
- **Radio serwera:** admin wpisuje w Panelu administratora link do strumienia (MP3 lub AAC) albo playlisty `.m3u` / `.pls` i **wybiera kanał, na którym ma grać** (domyślnie Lobby); każdy, kto jest na tym kanale, słyszy radio. Po usunięciu kanału z radiem radio wraca do Lobby. Radio cichnie, gdy ktoś mówi, i milknie po wyjściu z kanału radia albo po wyciszeniu dźwięku (deafen). Ustawienia → *Radio serwera*: włącznik i głośność (domyślnie 20%). Adres jest zapisany w `RadioUrl` w `config.json`, a klient łączy się z nim bezpośrednio. **Wymaga zaktualizowanego serwera.** Nie obsługuje Ogg/Vorbis ani HLS (`.m3u8`).
- **RDS radia:** obok nazwy kanału z radiem widać nazwę stacji i aktualnie grany utwór (np. `RDS ♪ Radio ZET – Artysta – Tytuł`), dla wszystkich na serwerze. Dane (metadane ICY w strumieniu, a gdy ich brak: status Icecast `status-json.xsl` i Shoutcast `7.html`) odczytuje **serwer** co ok. 15 s, więc klienci nie otwierają dodatkowych połączeń. **Wymaga zaktualizowanego serwera.**
- **Głośność główna do 200%** (suwak na dole menu): dla cichych rozmówców i słabych słuchawek. Powyżej 100% napis głośności robi się pomarańczowy, a podwójne kliknięcie na suwaku wraca do 100%. Miękki ogranicznik na wyjściu zapobiega trzeszczeniu przy mocnym wzmocnieniu.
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
