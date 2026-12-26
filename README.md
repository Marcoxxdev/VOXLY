# VOXLY

Prosty komunikator głosowy w stylu TeamSpeaka: **klient na Windows**, **serwer na Linuksie**, do 30 osób.
Autor: **Marcoxxdev**.

```
 Klient (Windows, WPF)  <--- UDP 9050, całość szyfrowana AES-256-GCM --->  Serwer (Linux, .NET)
```

## Funkcje

- **Kanały głosowe** z kolorowymi oznaczeniami: paleta 24 kolorów z podglądem po najechaniu oraz dowolny kolor HEX.
- **Rangi:** `Admin`, `Channel Admin`, `User` oraz **własne rangi** (do 5) z nazwą, kolorem plakietki i wybranymi uprawnieniami (opis niżej), z przejrzystym oknem **Zarządzaj** przy każdym użytkowniku.
- **Dostęp do kanałów według rang:** Admin wybiera, które rangi mogą wejść do kanału (np. kanał tylko dla Channel Adminów i Adminów).
- **Głośność poszczególnych użytkowników** (0-200%, wyciszanie), jak w TeamSpeaku.
- **Aktualizacje z poziomu programu** przez GitHub Releases (opis niżej).
- **Panel administratora jako osobna strona** w menu po lewej (tylko dla Admina) i **kolor interfejsu do wyboru** (ciemny, czerwony, zielony, niebieski, cyan, magenta).
- **Limit użytkowników** ustawiany przez Admina, **numer wersji** klienta i serwera w panelu admina oraz na głównym ekranie, **powiadomienia o wejściu na serwer na pasku tytułu** okna oraz link do pobrania najnowszej wersji.
- **Dźwięki powiadomień** i **powiadomienia w zasobniku Windows**, **wiadomości prywatne z historią** oraz **prywatne rozmowy głosowe 1:1**.
- **AFK po 2 minutach bezczynności**, **przeciąganie użytkowników na kanały** i **domyślny kanał po połączeniu**.
- **Wiele serwerów** na ekranie logowania: lista zapisanych serwerów (nazwę serwera ustawia Admin). Przy każdym serwerze widać liczbę osób online (np. `3/30 online`, kłódka = serwer z hasłem), odświeżaną co 10 s bez logowania. Serwer odpowiada na lekkie zapytanie UDP i ujawnia tylko liczbę osób, limit, nazwę i to, czy jest hasło; ograniczone do ok. 5 zapytań/s z jednego IP. Serwery ze starszą wersją nie odpowiadają i pokazują „brak odpowiedzi”, więc trzeba je zaktualizować.
- **Unikalne nicki:** serwer odrzuca nick zajęty przez kogoś innego (online lub offline).
- **Kolor kanału** wybierany jednym paskiem barw z suwakiem, paskiem jasności i polem HEX.
- **Rozmiar listy kanałów** (Ustawienia lub Ctrl + kółko myszy) i własna nazwa listy kanałów ustawiana przez Admina.
- **Klienci online i offline:** Admin widzi wszystkich, którzy kiedykolwiek weszli na serwer, i zarządza nimi (strona *Klienci*).
- **Test mikrofonu:** słyszysz siebie tak, jak usłyszą Cię inni (*Ustawienia → Test mikrofonu*).
- **Hasła kanałów** (kłódka przy kanale) i **opcjonalne hasło serwera**.
- **Przeciąganie kanałów myszą** (kolejność zapisuje się na serwerze).
- Zielona obwódka przy osobie, która mówi, czat tekstowy kanału, lista użytkowników.
- **Push-to-talk** pod klawiszem **lub przyciskiem myszy** (środkowy, boczne), działa też, gdy okno jest w tle. Alternatywnie wykrywanie głosu.
- **Szept** (prawy przycisk na osobie → *Klawisz szeptu...*): dopóki trzymasz klawisz, słyszy Cię tylko ta osoba. Wymaga wersji 2.8.5 na serwerze i u obu osób.
- **Skróty wyciszania** (*Ustawienia → Skróty wyciszania*): osobny klawisz lub przycisk myszy dla mikrofonu i dla głośników, działa też w tle. Każdy użytkownik ustawia je u siebie.
- Wybór mikrofonu i głośników, głośność, wyciszenie mikrofonu / dźwięku, pomiar opóźnienia.
- **Przetwarzanie dźwięku z mikrofonu** (*Ustawienia → Przetwarzanie dźwięku z mikrofonu*, jak w TeamSpeaku, wszystko działa lokalnie i od razu, bez ponownego łączenia):
  - **Usuń szumy w tle:** odejmowanie widmowe z filtrem Wienera; program uczy się poziomu szumu w przerwach między słowami (w testach na sygnale z szumem ok. 14 dB mniej szumu w ciszy przy zachowanej mowie).
  - **Usuwanie echa:** kasowanie echa akustycznego (adaptacyjny filtr NLMS w dziedzinie częstotliwości, pokrywa echo do ok. 250 ms). Jako sygnału odniesienia używa dokładnie tego, co leci do głośników; dostraja się do pokoju przez kilka pierwszych sekund rozmowy, a gdy mówicie jednocześnie, zamraża adaptację, żeby nie psuć Twojego głosu. Przy słuchawkach nie jest potrzebne.
  - **Redukcja echa:** gdy mówisz, głośność rozmówców jest płynnie zmniejszana o 6, 12 lub 18 dB, więc mniej dźwięku wraca do mikrofonu. Najlepiej działa razem z usuwaniem echa.
  - Domyślnie wszystkie trzy opcje są wyłączone. Przetwarzanie dodaje kilkanaście milisekund opóźnienia tylko wtedy, gdy opcja jest włączona. Test mikrofonu w ustawieniach pozwala usłyszeć efekt.
- **Dwujęzyczny instalator klienta** (polski i angielski): język wybierany jest według języka systemu, a gdy żaden nie pasuje, instalator pokazuje okno wyboru. Aktualizacja z poziomu programu uruchamia instalator w aktualnym języku programu.
- **Gra przy nicku** (*Ustawienia → Powiadomienia → Pokaż innym, w co gram*, domyślnie wyłączone): na końcu wiersza użytkownika widać np. `Gra w: Counter-Strike 2` (po angielsku `Playing: ...`). Klient co ok. 5 s sprawdza nazwy uruchomionych procesów i pokazuje tylko gry z wbudowanej listy (`Client/GameDetector.cs`, łatwo dopisać kolejne); nie otwiera procesów gier ani nie czyta ich pamięci, więc nie ma kontaktu z anticheatami. Inne programy nigdy nie są pokazywane. Własną grę widzisz u siebie od razu, a pod opcją w ustawieniach jest na żywo stan wykrywania (`Wykryto grę: ...`) oraz ostrzeżenie, jeśli serwer jest starszy i nie przekazuje gier innym. Serwer przekazuje grę dalej tylko w pamięci (nie zapisuje jej na dysk). Nowe komunikaty `SetGame` / `GameList` są ignorowane przez starsze wersje, więc nic się nie psuje przy mieszanych wersjach, ale grę zobaczą tylko osoby z nowym klientem na nowym serwerze.
- **Zakładka Serwery:** przy zalogowaniu widać listę zapisanych serwerów z liczbą osób online i przyciskiem **Przełącz**, który rozłącza i łączy z wybranym serwerem z zapisanymi danymi (nick, hasło). „Dodaj serwer” wraca do ekranu logowania.
- **Utrata pakietów:** pod pingiem w lewym panelu widać utratę pakietów głosu od serwera (ostatnie kilka sekund, liczona z numerów kolejnych pakietów); powyżej 1% robi się pomarańczowa, powyżej 5% czerwona i obniża pasek jakości połączenia.
- **Odzyskiwanie urządzeń audio:** po wyjęciu kabla słuchawek lub mikrofonu i ponownym włożeniu (także gdy Windows zmieni nazwę urządzenia, np. dopisze „2-”) program sam uruchamia dźwięk od nowa na właściwym urządzeniu, bez ponownego łączenia z serwerem. Sprawdza to co ok. 1,5 s; obejmuje zniknięcie wybranego urządzenia, jego powrót, zmianę urządzenia domyślnego i zawieszony strumień mikrofonu (3 s ciszy w danych).
- **Przezroczyste paski przewijania:** cienkie, bez tła i strzałek, z półprzezroczystym suwakiem, który po najechaniu robi się wyraźniejszy.
- **Awatary** (*Ustawienia → Awatar → Wybierz awatar...*): po kliknięciu otwiera się okno z gotowymi awatarami (zamiast długiej listy w ustawieniach). Przycisk **Własny obraz...** wczytuje plik (PNG, JPG, BMP, GIF, TIFF, ICO), a w oknie dopasowania przeciągasz obraz myszką, zmieniasz powiększenie (suwak lub kółko myszy) i wybierasz **Wypełnij koło** albo **Cała grafika**. Obraz jest zmniejszany lokalnie do 64x64 px i wysyłany jako surowe piksele (ok. 10 do 16 KB), więc inni klienci nie dekodują żadnego formatu obrazu z sieci. Serwer tylko sprawdza rozmiar i przekazuje go dalej, trzyma go wyłącznie w pamięci (nie zapisuje na dysk), a klient wysyła go po każdym zalogowaniu; nowo zalogowani dostają awatary osób, które już są na serwerze. Własny awatar jest zapisany w `%AppData%\Voxly\avatar.dat`. Starsze serwery i klienty ignorują nowe komunikaty (osoby z własnym awatarem są dla nich pokazane jak bez awatara, z literą z nicku), a w ustawieniach pojawia się ostrzeżenie, gdy serwer nie obsługuje własnych awatarów.
- **Własna ikona** programu, instalatora i okna klienta (`Client/Assets/voxly.ico`, `voxly.png`; żeby ją zmienić, podmień oba pliki i zbuduj ponownie).
- **50 awatarów do wyboru** (*Ustawienia → Awatar*), widocznych dla wszystkich na serwerze; zmiana działa od razu.
- **Interfejs po polsku i po angielsku** (wybór na ekranie logowania i w *Ustawieniach*, zmiana działa od razu; domyślnie język systemu).
- **Automatyczne łączenie po utracie połączenia** (np. po restarcie serwera): klient ponawia próby, aż się uda, albo do kliknięcia „Anuluj". Można to wyłączyć w *Ustawieniach*.

## Własne rangi i edycja uprawnień

Admin tworzy je w *Panel administratora → Rangi → Dodaj rangę* (nazwa do 24 znaków, kolor plakietki, uprawnienia). Można mieć do 5 własnych rang; zapisują się na serwerze w `roles.json`. Uprawnienia dotyczą całego serwera i można je edytować w dowolnej chwili (zmiana działa od razu u wszystkich):

| Uprawnienie | Co daje |
|---|---|
| Wchodzenie do każdego kanału | ignoruje listę dostępu kanału i hasła kanałów |
| Zarządzanie kanałami | tworzenie, edycja (nazwa, kolor, hasło, dostęp), usuwanie i kolejność kanałów |
| Przenoszenie użytkowników | przenoszenie osób między kanałami i do Lobby |
| Rozłączanie użytkowników | wyrzucanie z serwera |
| Bany i zmiany na liście klientów | ban, odban, usuwanie klientów z rejestru |
| Nadawanie rang | nadawanie User i własnych rang, **nigdy z większymi uprawnieniami niż ma nadający** |
| Podgląd listy klientów | zakładka Klienci |
| Podgląd dziennika | dziennik zdarzeń w panelu |
| Ustawienia serwera | hasło serwera, limit osób, nazwa listy kanałów |

Zabezpieczenia: tylko **Admin** tworzy, edytuje i usuwa rangi oraz nadaje Admina i Channel Admina. Osoba z uprawnieniem „Nadawanie rang” nie ruszy Admina, Channel Admina ani kogoś, kto ma uprawnienia, których sama nie ma, i nie nada rangi z większą liczbą uprawnień niż własna. Osoby z uprawnieniami do wyrzucania, banowania i przenoszenia nie mogą tego robić Adminowi ani osobom z wyższymi uprawnieniami. Usunięcie rangi przywraca osoby z nią do User i czyści jej dostęp do kanałów. Nowa ranga ma od razu dostęp do istniejących kanałów (zmienisz to w oknie edycji kanału, gdzie własne rangi pojawiają się obok User i Channel Admin). Starsze wersje klienta widzą osoby z własną rangą jak zwykłych użytkowników (bez uprawnień), więc nic się nie psuje.

## Rangi wbudowane i uprawnienia

| | User | Channel Admin | Admin |
|---|:-:|:-:|:-:|
| Wejście do kanałów (z hasłem, jeśli ustawione), głos, czat | ✓ | ✓ | ✓ |
| Wejście do swojego kanału bez hasła | | ✓ | ✓ |
| Edycja swojego kanału (nazwa, kolor, hasło) | | ✓ | ✓ |
| Przenoszenie osób ze swojego kanału do Lobby | | ✓ | ✓ |
| Tworzenie, usuwanie i przesuwanie kanałów | | | ✓ |
| Nadawanie rang (przycisk **Zarządzaj** przy użytkowniku) | | | ✓ |
| Ustawianie, które rangi mogą wejść do kanału | | | ✓ |
| Hasło wejścia na serwer (Panel administratora) | | | ✓ |
| Lista klientów online i offline, bany, rozłączanie, usuwanie z listy | | | ✓ |

- **Rangi nadane przez Admina są stałe.** Serwer zapisuje je w `ranks.json` i przywraca przy każdym kolejnym połączeniu, także po restarcie serwera. Użytkownika rozpoznaje po losowym identyfikatorze komputera (`ClientId` w `%AppData%\Voxly\settings.json`), a nie po nicku, więc zmiana nicku nie zabiera rangi, a podszycie się pod cudzy nick nie daje jego rangi.
- **Admin:** nadaje go Admin (prawy przycisk → „Ranga: Admin") albo każdy, kto w *Ustawienia → Administrator* wpisze hasło z `config.json` serwera (`AdminPassword`). Hasło daje najwyższą rangę (Admin) **na stałe**: serwer zapisuje ją tak samo jak rangę nadaną ręcznie. Cofnięcie: prawy przycisk na użytkowniku → „Ranga: User\" albo usunięcie wpisu z `ranks.json`.
- **Channel Admin:** nadaje go Admin (prawy przycisk na użytkowniku → „Ranga: Channel Admin"). Dotyczy kanału, w którym użytkownik jest w chwili nadania. Po usunięciu kanału ranga znika.
- Ranga „User" odbiera zapisaną rangę. Reinstalacja Windows lub usunięcie `settings.json` tworzy nowy identyfikator, więc ranga nie wróci (trzeba ją nadać ponownie); skopiowanie `settings.json` na inny komputer przenosi tożsamość.

## Zarządzanie użytkownikami i dostęp do kanałów

- **Zarządzanie:** przy każdym użytkowniku, którym możesz zarządzać, widać przycisk **Zarządzaj** (na liście kanałów; prawy przycisk na użytkowniku też go otwiera). Okno pokazuje trzy rangi z opisami, zaznacza aktualną i podświetla wybraną. Dla Channel Admina wybierasz kanał z listy. Przycisk „Zapisz rangę" jest aktywny dopiero po zmianie. Nie zmienisz własnej rangi. Channel Admin widzi tylko akcję „Przenieś do Lobby" dla osób ze swojego kanału.
- **Dostęp do kanału:** *Dodaj kanał* lub prawy przycisk na kanale → *Kto może wejść do kanału* (User / Channel Admin; Admin zawsze ma dostęp). Kanał z ograniczeniem ma plakietkę z listą rang i jest przygaszony dla osób bez dostępu. Lobby jest zawsze otwarte. Channel Admin zawsze wchodzi do swojego kanału. Dostęp zmienia tylko Admin. Jeśli zmiana dostępu lub rangi odbiera komuś wstęp do kanału, w którym jest, serwer przenosi go do Lobby.
- Dostęp według rang działa razem z hasłem kanału: najpierw sprawdzana jest ranga, potem hasło.

## Klienci online i offline (Admin)

Serwer zapamiętuje każdego klienta (po identyfikatorze, który program nadaje sobie przy pierwszym uruchomieniu) w pliku `clients.json`. Admin widzi ich na stronie **Klienci** (przycisk w pasku bocznym pojawia się po zalogowaniu jako Admin).

- **Lista na żywo:** status (zielony = online, szary = offline, czerwony = zbanowany), kanał, w którym jest osoba online, albo „ostatnio widziany" dla offline. Online na górze. Licznik oraz wyszukiwanie po nicku i filtr (Wszyscy, Online, Offline, Zbanowani). Lista odświeża się sama, dopóki masz otwartą tę stronę.
- **Zarządzaj** przy kliencie otwiera okno:
  - **ranga** (User, Channel Admin, Admin), także dla klienta **offline**: obowiązuje od jego następnego wejścia i jest zapisana na stałe,
  - **Rozłącz z serwera** (tylko online): klient dostaje komunikat i nie łączy się automatycznie,
  - **Zbanuj / Odbanuj:** zbanowany klient jest rozłączany i odrzucany przy logowaniu, a ban zostaje po restarcie serwera,
  - **Usuń z listy** (tylko offline): kasuje wpis razem z zapisaną rangą.
- **Zabezpieczenia:** nie wykonasz akcji na samym sobie, a Admina trzeba najpierw zdegradować, żeby go zbanować. Wpisy bez rangi i bez bana, nieaktywne od 90 dni, są usuwane automatycznie.
- **Ograniczenie:** ban dotyczy identyfikatora klienta, więc reinstalacja programu lub usunięcie `%AppData%\Voxly\settings.json` nadaje nowy identyfikator i omija ban. To ochrona przed przypadkowymi gośćmi, nie przed zdeterminowanym użytkownikiem.
- Dotychczasowy plik `ranks.json` zostaje automatycznie zaimportowany do `clients.json` przy pierwszym uruchomieniu nowego serwera.

## Awatary

Do wyboru jest 19 awatarów w stylu kreskówkowym (*Ustawienia → Awatar*) oraz opcja „Aa" (litera z nicku). Obrazki leżą w `Client/Assets/Avatars/` i są wkompilowane w program. Nowy awatar widzą inni tylko wtedy, gdy serwer jest w tej samej wersji.
Uwaga prawna: dopilnuj, żeby grafiki w publicznym repozytorium były Twoje albo miały odpowiednią licencję. Postacie przypominające bohaterów znanych gier mogą być zgłaszane jako naruszenie praw autorskich.

## Dźwięki i powiadomienia

*Ustawienia → Powiadomienia* ma dwa przełączniki:
- **Dźwięki:** krótkie tony generowane przez program (bez plików), grane na wybranym urządzeniu wyjściowym z głośnością główną. Osobne dźwięki dla: wejścia kogoś na Twój kanał, wyjścia z Twojego kanału, przyznania Ci rangi, utraty połączenia, nowej wiadomości prywatnej i dzwonka rozmowy. Przy wyciszeniu dźwięku (słuchawki) nic nie gra.
- **Zasobnik Windows:** program ma ikonę przy zegarze (dwuklik lub „Pokaż VOXLY" przywraca okno, „Zakończ" zamyka program). Dymek pokazuje, **kto wszedł na serwer i kto z niego wyszedł**, a także nową wiadomość prywatną i dzwoniącą osobę. Domyślnie dymki pojawiają się zawsze; opcja „Pokazuj tylko, gdy okno programu jest nieaktywne" to zmienia. Przycisk **Wyślij testowe powiadomienie** (Ustawienia) pozwala sprawdzić, czy Windows je wyświetla. Jeśli test nic nie pokazuje, włącz powiadomienia w *Ustawienia Windows → System → Powiadomienia* i wyłącz Asystenta skupienia (Nie przeszkadzać).

## Wiadomości prywatne i rozmowy głosowe

- Ikona dymka przy użytkowniku (albo prawy przycisk → *Wiadomość prywatna...*) otwiera okno rozmowy z **historią**. Historia jest zapisana **tylko na Twoim komputerze** (`%AppData%\Voxly\history`, ostatnie 300 wiadomości na rozmówcę). Nieprzeczytane wiadomości widać jako licznik przy ikonie.
- Przycisk **Zadzwoń** w oknie rozmowy zaczyna prywatną rozmowę głosową 1:1. Rozmówca dostaje dzwonek, okno z przyciskami „Odbierz / Odrzuć" i dymek w zasobniku. Podczas rozmowy Twój głos słyszy **tylko rozmówca** (nie kanał), a kanał nadal słyszysz. Rozmowa działa między dowolnymi kanałami. Bez odpowiedzi po 30 s dzwonienie się anuluje.
- Ograniczenia: wiadomości można wysyłać tylko do osób **online** (serwer ich nie przechowuje), a rozmowa jest jedna naraz. Wiadomości nie mają szyfrowania end-to-end: idą szyfrowanym połączeniem do serwera, więc administrator serwera technicznie mógłby je podejrzeć.

## AFK

Gdy przez **2 minuty** nie ruszasz myszą ani klawiaturą (w całym systemie), a nie mówisz do mikrofonu, przy Twoim nicku pojawia się znacznik **AFK**, a awatar jest przygaszony. Znika po pierwszym ruchu. Prawy przycisk myszy na użytkowniku nadal otwiera zarządzanie (przycisk „Zarządzaj" przy nicku zastąpił znacznik AFK i ikona wiadomości, na stronie *Klienci* zostaje).

## Przeciąganie użytkowników i domyślny kanał

- **Przeciągnij nick na kanał**, żeby tam przejść (swoją osobę przeciąga każdy i obowiązuje hasło oraz ranga kanału). **Admin** może w ten sposób przenosić także innych, a przenoszony dostaje komunikat.
- *Ustawienia → Domyślny kanał po połączeniu*: kanał, na który wejdziesz od razu po połączeniu z danym serwerem (także po automatycznym ponownym połączeniu). Zapamiętywany osobno dla każdego serwera.

## Limit użytkowników, wersje i pasek tytułu

- **Limit użytkowników:** Admin ustawia go w *Panel administratora → Maksymalna liczba użytkowników* (1-200). Zmiana działa od razu dla nowych połączeń, osoby już połączone nie są rozłączane. Wartość zapisuje się w `config.json` (`MaxUsers`).
- **Wersja:** numer wersji klienta widać w lewym dolnym rogu okna głównego, na ekranie logowania i w Ustawieniach, a w panelu admina razem z **wersją serwera** (przydatne, gdy klient i serwer się rozjadą).
- **Link do pobrania:** niebieski napis **VOXLY** w lewym dolnym rogu otwiera w przeglądarce bezpośredni link do najnowszego instalatora: `https://github.com/<konto>/<repozytorium>/releases/latest/download/Voxly-Setup.exe` (konto i repozytorium z `GitHubRepo` w `Client/VoiceClient.csproj`). Obok napisu jest **mała ikonka kopiowania**: jedno kliknięcie kopiuje ten adres do schowka (ikonka na chwilę zmienia się w ptaszek).
- **Pasek tytułu:** program ma własny pasek na górze (tam, gdzie minimalizacja, pełne okno i zamknięcie). Gdy ktoś **wejdzie na serwer** (zielony tekst) lub **z niego wyjdzie** (pomarańczowy), po pasku **płynie tekst z lewej do prawej**; kolejne komunikaty czekają w kolejce. Dymek w zasobniku Windows pojawia się dodatkowo (patrz wyżej).
- **Nazwa serwera z listy kanałów:** na ekranie łączenia nie ma pola z nazwą serwera. Po połączeniu program pobiera nazwę z nazwy listy kanałów ustawionej przez Admina w panelu administratora (zamiast „Kanały Głosu") i zapisuje ją na liście serwerów; zmiana nazwy przez Admina aktualizuje się przy następnym połączeniu. Do pierwszego połączenia na liście widać adres serwera.

## Panel administratora i kolor interfejsu

- **Panel administratora** jest osobną stroną w menu po lewej, między „Ustawienia" a „Sprawdź aktualizacje", i **widać go tylko po zalogowaniu jako Admin**. Zawiera: hasło wejścia na serwer, limit użytkowników, nazwę listy kanałów oraz wersje klienta i serwera. Logowanie hasłem admina zostaje w *Ustawienia → Administrator* (po zalogowaniu przycisk panelu pojawia się w menu).
- **Kolor interfejsu** (*Ustawienia → Kolor interfejsu*): ciemny (domyślny), czerwony, zielony, niebieski, cyan i magenta. Każdy użytkownik wybiera własny, wybór zapisuje się w jego ustawieniach i działa od razu w całym programie. Okna rozmów prywatnych, które są już otwarte, odświeżą kolory po ponownym otwarciu.

## Dziennik zdarzeń (panel admina)

*Panel administratora → Dziennik zdarzeń* pokazuje **wszystkie wejścia i wyjścia użytkowników z dokładną godziną** (data i godzina w czasie Twojego komputera), najnowsze na górze, odświeżane na żywo. Rodzaje wpisów:
- **wszedł na serwer** (zielony),
- **wyszedł z serwera** (szary): normalne rozłączenie,
- **utrata połączenia** (czerwony): zerwanie sieci, przekroczenie czasu, a także stara „wisząca" sesja zastąpiona przy ponownym wejściu tej samej osoby,
- **rozłączony przez administratora** (pomarańczowy): wyrzucenie lub ban.

Dziennik jest zapisywany na serwerze w pliku `journal.json` (ostatnie 2000 zdarzeń) i przetrwa restart serwera. Dziennik widzi tylko Admin. Pod listą jest przycisk *Usuń dziennik zdarzeń* (po zatwierdzeniu kasuje wszystkie wpisy, bezpowrotnie).

## Zabezpieczenia i niezawodność serwera

- **Hasła:** błędne hasło serwera, admina lub kanału jest liczone per adres IP. 5 błędów w 10 minut blokuje próby haseł z adresu na 1 minutę, kolejne serie podwajają blokadę (do ok. 64 min). W czasie blokady hasła nie są sprawdzane (także poprawne), a zdarzenie jest w logu serwera.
- **Spam i flood:** czat (kanałowy i prywatny) do 5 wiadomości na 5 s na osobę; głos do 120 pakietów na sekundę i 1000 bajtów na pakiet (normalnie 50 na sekundę po ok. 80 bajtów). Stały nadmiar rozłącza nadawcę.
- **Pliki serwera:** zapis jest atomowy, a poprzednia wersja `config.json`, `channels.json`, `clients.json` i `roles.json` zostaje jako `*.bak` (uszkodzony plik jest odczytywany z kopii automatycznie). Dziennik `journal.json` jest zapisywany co najwyżej co 5 s i przy zamknięciu serwera.

## Panel WWW: Voxly Web (zarządzanie serwerem z przeglądarki)

**Voxly Web 1.2.0** (folder `Web/`, PHP 8.3+, bez frameworków i bazy danych) to panel administracyjny w przeglądarce: przegląd z drzewem kanałów na żywo, klienci (osoby online i cały rejestr: przenoszenie, rozłączanie, ban, rangi), kanały (nazwa, kolor, hasło, dostęp rang, kolejność), własne rangi z uprawnieniami, bany, dziennik zdarzeń i ustawienia serwera. Polski i angielski. Szczegóły i instalacja: `Web/README.md`.

Jak to działa: serwer głosowy ma opcjonalne, lokalne **API panelu** (port TCP), a Voxly Web (PHP na Twoim hostingu) łączy się z nim po stronie serwera WWW. Przeglądarka rozmawia tylko z Voxly Web przez zwykły HTTPS, więc nie trzeba reverse proxy do portu panelu.

Włączenie API: w `config.json` serwera ustaw
```
"WebPanelEnabled": true,
"WebPanelBind": "127.0.0.1",
"WebPanelPassword": "co-najmniej-8-znakow"
```
i zrestartuj serwer (na Linuksie instalator zrobi to sam: `sudo bash voxly-server-install.sh --port 9050 --web`, hasło panelu zostanie wygenerowane i wypisane). API słucha po TCP **na tym samym numerze portu co serwer głosowy** (`Port`, UDP), więc w Voxly Web wpisujesz ten sam adres i port co w programie. Gdy `WebPanelEnabled` jest `false` albo hasło ma mniej niż 8 znaków, API jest wyłączone. Starsze konfiguracje z osobnym `"WebPanelPort": 8080` (instalator `--web 8080`) działają dalej bez zmian i panel słucha wtedy na tym porcie. Następnie wgraj Voxly Web na hosting, ustaw hasło do panelu przy pierwszym uruchomieniu i w zakładce **Serwery** dodaj serwer: adres `127.0.0.1` (lub IP serwera) i port serwera (np. `9050`), hasło to `WebPanelPassword`. Serwerów możesz dodać wiele, każdy ze swoim portem i hasłem.

- API to **port TCP** (ten sam numer co port UDP serwera głosowego, ale to osobny protokół, więc nie kolidują) z **pełnymi uprawnieniami Admina**, więc domyślnie słucha tylko lokalnie (`127.0.0.1`). **Nie otwieraj tego portu w firewallu.** Gdy Voxly Web stoi na innej maszynie, ustaw `WebPanelBind` na adres dostępny z niej i ogranicz dostęp firewallem (ruch między PHP a API idzie zwykłym HTTP).
- Logowanie hasłem panelu (`WebPanelPassword`, osobnym od hasła admina), token sesji ważny 8 godzin bezczynności. Po 5 błędnych hasłach adres IP jest blokowany na 5 minut. Zmiany z panelu są wpisywane do logu serwera z adresem IP.
- Wymaga serwera 2.7.0 lub nowszego (zalecany 2.7.1+, a od 2.8.2 wystarcza `WebPanelEnabled` bez osobnego portu). Klient głosowy nie wymaga zmian.

## Dźwięki powiadomień

Program ma wbudowane dźwięki dla zdarzeń (wejście i wyjście z kanału, Admin, zmiana i tworzenie kanału, utrata połączenia, wysoki ping, ranga i inne). Włączysz je w **Ustawienia → Powiadomienia**, gdzie jest też osobny suwak głośności dźwięków (domyślnie 20%). Przycisk *Folder z własnymi dźwiękami...* otwiera folder `sounds` (obok `settings.json`): wrzuć tam `.wav` lub `.mp3` o nazwie zdarzenia (np. `welcome.wav`), a zastąpi dźwięk wbudowany. Pełna lista nazw jest w `README.txt` w tym folderze. Wbudowane dźwięki są w `Client/Assets/Sounds/*.wav` (WAV 16-bit, 44,1 kHz, mono).

## Radio serwera

Admin (lub ranga z uprawnieniem *Ustawienia serwera*) wpisuje w **Panelu administratora → Radio serwera** link do radia internetowego (bezpośredni strumień MP3/AAC albo playlista `.m3u` / `.pls`) i wybiera **kanał, na którym radio ma grać** (domyślnie Lobby). Każdy, kto jest na tym kanale, słyszy radio (osobna głośność i włącznik: **Ustawienia → Radio serwera**). Radio cichnie, gdy ktoś mówi, i milknie po wejściu na inny kanał albo po wyciszeniu dźwięku. Każdy klient łączy się z radiem bezpośrednio (nie przez serwer VOXLY), więc serwer radia widzi adresy IP słuchaczy. Nie działają strumienie Ogg/Vorbis ani HLS (`.m3u8`).

Jeśli playlista `.m3u` / `.pls` zawiera **kilka stacji**, admin (lub ranga z uprawnieniem *Ustawienia serwera*) przełącza je **kółkiem myszy po najechaniu na RDS**: w dół następna, w górę poprzednia. Zmiana jest wspólna dla wszystkich na kanale z radiem, a numer stacji widać w RDS (np. `[2/5]`).

Obok nazwy kanału z radiem widać **RDS**: nazwę stacji i aktualny utwór. Odczytuje je serwer co ok. 15 s z metadanych strumienia (ICY), a gdy ich brak, ze strony statusu Icecast lub Shoutcast, więc działa to tylko dla stacji, które podają tytuł. Co dokładnie serwer odczytał (i dlaczego nie ma tytułu), widać w jego logu: `sudo journalctl -u voxly-PORT -n 30`.

## Nakładka w grach (overlay)

**Ustawienia → Nakładka w grach.** Mały, półprzezroczysty panel w wybranym rogu ekranu (lewy/prawy, górny/dolny), na wierzchu nad grą:

- **kto aktualnie mówi** (osoby z Twojego kanału, w tym Ty), z avatarem i zielonym obramowaniem,
- **kto wszedł na serwer lub z niego wyszedł** (z avatarem; wpis znika po kilku sekundach),
- **opóźnienie (ping)**: opcjonalne, osobny przełącznik.

Nakładka jest „przezroczysta" dla myszki i klawiatury (nie zabiera fokusu grze), pojawia się na monitorze z aktywnym oknem i znika po rozłączeniu z serwerem. Przycisk *Pokaż podgląd nakładki* pokazuje przykładowe wpisy bez łączenia się z serwerem. Widać ją w grach w trybie **okno** lub **okno bez obramowania**; w prawdziwym trybie pełnoekranowym wyłącznym Windows nie pozwala rysować nad grą. VOXLY nie wstrzykuje się w procesy gier, więc nie ma kontaktu z anticheatami.

## Test mikrofonu

*Ustawienia → Test mikrofonu (słyszę siebie)* odtwarza Twój głos po przejściu przez ten sam kodek, który słyszą inni. Test działa według wybranego trybu nadawania (wykrywanie głosu lub push-to-talk), więc sprawdzasz realne ustawienia. Użyj słuchawek, bo na głośnikach pojawi się sprzężenie. Test działa po połączeniu z serwerem i wyłącza się po rozłączeniu.

## Głośność poszczególnych użytkowników

Przy każdej innej osobie jest ikona głośnika (na liście kanałów), a prawy przycisk na użytkowniku → *Głośność użytkownika...* otwiera to samo okienko. Suwak ustawia głośność od 0 do 200% (powyżej 100% dźwięk jest wzmacniany, z ograniczeniem przesterowania), jest też „Wycisz tego użytkownika" i „Przywróć 100%". Zmiana działa od razu, dotyczy tylko Ciebie i jest zapamiętywana **dla danego nicku** w `settings.json`. Gdy głośność jest zmieniona, przy użytkowniku widać procent (albo „wyciszony").

## Aktualizacje z poziomu programu (GitHub)

Klient zawsze sprawdza przy starcie (tej funkcji nie da się wyłączyć) najnowsze wydanie w repozytorium GitHub. Jeśli jest nowsze od zainstalowanej wersji, na górze okna pojawia się baner **„Aktualizuj teraz"**. Program pobiera `Voxly-Setup.exe`, **sprawdza jego sumę SHA-256**, uruchamia instalator po cichu, zamyka się i po instalacji startuje sam w nowej wersji. Ręczne sprawdzenie: *Ustawienia → Sprawdź aktualizacje*.

### Jednorazowa konfiguracja

1. Załóż **publiczne** repozytorium na GitHubie (dla prywatnego klient nie ma jak pobrać wydania) i wgraj do niego zawartość tego folderu:
   ```
   git init
   git add .
   git commit -m "VOXLY"
   git branch -M main
   git remote add origin https://github.com/TWOJE_KONTO/TWOJE_REPO.git
   git push -u origin main
   ```
2. W `Client/VoiceClient.csproj` ustaw swoje repozytorium (domyślnie `Marcoxxdev/Voxly`):
   ```xml
   <AssemblyMetadata Include="GitHubRepo" Value="TWOJE_KONTO/TWOJE_REPO" />
   ```
3. Wydanie pierwszej wersji (to ją będą instalować użytkownicy, pobierając `Voxly-Setup.exe` z zakładki *Releases*).

### Wydawanie nowej wersji

```
git tag v1.3.1
git push origin v1.3.1
```

Workflow `.github/workflows/release.yml` sam zbuduje klienta i instalator (wersja z tagu), policzy sumę SHA-256 i utworzy wydanie z plikami `Voxly-Setup.exe`, `Voxly-Setup.exe.sha256` oraz instalatorem serwera Linux (`voxly-server-install.sh`, `Voxly-Server-linux.tar.gz`). Użytkownicy zobaczą baner przy następnym uruchomieniu. Numer wersji w tagu musi być wyższy od poprzedniego (`v1.3.1` > `v1.3.0`).

Uwagi:
- Aktualizowany jest **klient**. Serwer aktualizujesz ręcznie: nowym `voxly-server-install.sh` (konfiguracja i kanały zostają). Gdy zmienia się protokół (klucz `VOXLY-N` w `Shared/Protocol.cs`), zaktualizuj oba, bo inaczej serwer odrzuci stare klienty.
- Wydanie bez pliku `.sha256` (i bez pola `digest` GitHuba przy instalatorze) jest odrzucane przez klienta, żeby nie uruchamiać niezweryfikowanego pliku.
- Instalator nie jest podpisany certyfikatem, więc przy pierwszej instalacji SmartScreen może pokazać ostrzeżenie. Aktualizacje z poziomu programu uruchamiają instalator po cichu.
- Limit GitHub API bez logowania to 60 zapytań na godzinę z jednego adresu IP, co w zupełności wystarcza.

## Instalacja

### Serwer (Linux, np. VPS z Ubuntu/Debian)

```
tar xzf Voxly-Server-linux.tar.gz
cd voxly-server
sudo bash voxly-server-install.sh
```

Skrypt sam doinstaluje .NET, zbuduje serwer, zapyta o port UDP (domyślnie 9050), zainstaluje usługę systemd `voxly-PORT` w katalogu `/opt/voxly-PORT`, wygeneruje hasło admina i otworzy ten port w `ufw`/`firewalld`. Uruchom instalator ponownie z innym portem, żeby postawić kolejny, niezależny serwer na tym samym VPS. Otwórz ten port także u dostawcy VPS lub na routerze. Szczegóły: `Installer/linux/INSTALACJA.md`.

**Hasło wejścia na serwer** jest domyślnie wyłączone. Admin włącza je w kliencie: *Panel administratora → „Wymagaj hasła do wejścia na serwer" → hasło → Zapisz*. Hasło zapisuje się w `/opt/voxly-PORT/config.json`. Gdy jest włączone, klient musi je wpisać na ekranie logowania.

### Klient (Windows 10/11)

Uruchom **`Voxly-Setup.exe`**. Środowisko .NET jest wbudowane w program, a instalator sam pobierze i zainstaluje Microsoft Visual C++ Runtime, jeśli go brakuje. Potem: adres serwera (np. `203.0.113.5` lub `203.0.113.5:9050`), nick, hasło (tylko jeśli serwer je wymaga).

## Budowanie ze źródeł (Windows)

Uruchom `build-all.bat`. Skrypt zainstaluje przez winget tylko **.NET 8 SDK**, jeśli go brakuje (przy pierwszym razie może poprosić o ponowne uruchomienie). Lokalnie buduje klienta i instalator serwera, bez Inno Setup. Instalator klienta `Voxly-Setup.exe` buduje za Ciebie GitHub po wypchnięciu tagu (workflow `release.yml`); to z niego korzystają klienci przy aktualizacji z poziomu programu. Wynik w `dist\`:

- `dist\client\Voxly.exe`: klient bez instalatora,
- `voxly-server-install.sh` i `Voxly-Server-linux.tar.gz`: instalator serwera (wymaga `bash`, czyli WSL lub Git Bash; bez niego uruchom `./make-linux-installer.sh` na Linuksie).

Po każdej zmianie w `Server/` lub `Shared/` wygeneruj instalator serwera ponownie, bo zawiera kopię źródeł.

Struktura: `Client/` (WPF), `Server/` (konsola .NET), `Shared/Protocol.cs` (wspólny protokół i kryptografia), `Installer/` (Inno Setup + Linux).

## Bezpieczeństwo

- Przy połączeniu klient i serwer wymieniają klucze (ECDH P-256). Całe sterowanie (hasła, czat, polecenia) idzie zaszyfrowane kluczem sesji (AES-256-GCM).
- Głos jest szyfrowany AES-256-GCM kluczem wydawanym po zalogowaniu. Serwer przekazuje go dalej tylko w obrębie kanału.
- **Nie ma uwierzytelniania serwera** (ochrona przed podsłuchem, nie przed aktywnym atakiem „man in the middle"). Dla grupy znajomych to wystarczy.
- Hasło serwera i hasło admina są w `config.json` jawnym tekstem (plik ma uprawnienia 600). Hasła kanałów są zapisywane jako hasze (PBKDF2).
- Po 5 błędnych hasłach połączenie jest zrywane, a niezalogowane połączenia wygasają po 10 s.

## Ustawienia klienta

Zapisują się w `%AppData%\Voxly\settings.json`: urządzenia audio, tryb nadawania, język, automatyczne łączenie i identyfikator klienta `ClientId` (zawsze, bo odpowiada za stałe rangi; nie udostępniaj tego pliku). Przy „Zapamiętaj dane" zapisuje się tam też adres, nick i hasło serwera (jawnym tekstem).

## Rozwiązywanie problemów

| Problem | Co sprawdzić |
|---|---|
| „Nie można połączyć się z serwerem" | Adres, port UDP serwera, np. 9050 (firewall, router, panel VPS), `systemctl status voxly-PORT`. |
| „Serwer wymaga hasła" / „Nieprawidłowe hasło serwera" | Hasło ustawia admin w Panelu administratora. |
| „Serwer odrzucił połączenie" | Limit 30 osób albo klient i serwer z różnych wersji (wersja 1.4 klienta i serwera musi być zainstalowana po obu stronach, protokół się zmienił). |
| Nikt mnie nie słyszy | Mikrofon wyciszony (czerwony przycisk), zbyt wysoki próg wykrywania głosu, tryb push-to-talk bez wciśniętego klawisza, złe urządzenie. |
| Admin: „Administrator nie ustawił hasła" | W `config.json` zmień `AdminPassword` z wartości domyślnej i zrestartuj usługę. |
| SmartScreen blokuje instalator | „Więcej informacji → Uruchom mimo to" (program nie jest podpisany certyfikatem). |

## Historia zmian

Zmiany w każdej wersji opisuje plik [CHANGELOG.md](CHANGELOG.md).

## Licencja

Kod VOXLY jest udostępniony na licencji **MIT** (plik `LICENSE`, autor: Marcoxxdev): możesz go używać, zmieniać i rozpowszechniać, zachowując informację o prawach autorskich.
Program korzysta z bibliotek innych autorów (LiteNetLib, NAudio, Concentus), które mają własne licencje. Ich warunki znajdziesz na stronach tych pakietów w serwisie NuGet. Gotowy instalator zawiera też środowisko uruchomieniowe .NET od Microsoftu (licencja MIT).
Awatary to zwykłe emoji Unicode, a w repozytorium nie ma grafik ani postaci z cudzych gier.
