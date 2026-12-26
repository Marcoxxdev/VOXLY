# Voxly Web

Panel administracyjny serwerów **Voxly** w przeglądarce (PHP 8.3+, bez frameworków, bez bazy danych).
Wygląd i układ aplikacji na bazie *Maras TS3 Panel* (MIT, © 2026 Maras), w niebieskim motywie Voxly. Wersja **1.2.0**.

Logujesz się do samego panelu (jedno hasło), a **serwery Voxly dodajesz już w panelu**: wpisujesz adres IP lub domenę i port serwera (ten sam co w programie) oraz hasło panelu serwera. Możesz mieć wiele serwerów i przełączać je jednym kliknięciem.

Panel działa **po stronie serwera WWW**: PHP łączy się z panelem serwera Voxly, a przeglądarka rozmawia tylko z tą aplikacją przez zwykły HTTPS z Twojego Apache/nginx. Nie potrzeba `ProxyPass` ani certyfikatu na porcie panelu serwera.

## Co potrafi

| Moduł | Funkcje |
|---|---|
| **Serwery** | dodawanie po IP/domenie i porcie serwera, test połączenia, edycja, usuwanie, wybór aktywnego serwera (przełącznik w nagłówku) |
| **Przegląd** | online / limit, liczba kanałów i rang, czas pracy, drzewo kanałów i osób na żywo |
| **Klienci** | osoby online (przenoszenie, do Lobby, rozłączenie, ban, ranga) oraz cały rejestr klientów (ranga, ban/odban, usuwanie) |
| **Kanały** | tworzenie, edycja (nazwa, kolor, hasło, dostęp dla rang), usuwanie, kolejność (przeciąganie lub strzałki) |
| **Rangi** | własne rangi (do 5) z uprawnieniami i kolorem, wbudowane User / Channel Admin / Admin |
| **Bany** | lista zbanowanych, odbanowanie, usuwanie z rejestru |
| **Dziennik** | wejścia i wyjścia z serwera, filtr i szukajka |
| **Ustawienia** | nazwa listy kanałów, limit osób, hasło wejścia na serwer |
| **Konto panelu** | zmiana hasła do panelu |

Języki: polski i angielski (przełącznik w nagłówku).

## Wymagania

- Hosting z **PHP 8.3+** (rozszerzenia `mbstring`, `sodium`; `curl` zalecany, bez niego użyty zostanie `allow_url_fopen`).
- Prawo zapisu do katalogu `storage/` dla serwera WWW.
- Serwery Voxly z włączonym panelem. **Od 2.8.2** wystarczy w `config.json` serwera `"WebPanelEnabled": true` i `WebPanelPassword` (min. 8 znaków): panel słucha po TCP na tym samym numerze portu co serwer głosowy (`Port`, UDP), więc w panelu wpisujesz ten sam port co w programie. Serwery **2.7.0–2.8.1** używają osobnego `WebPanelPort`, który wtedy wpisujesz w panelu. Zalecane 2.7.1 lub nowsze (dopiero one pokazują przyciski bana i rangi na liście osób online; w zakładce „Wszyscy klienci” działają zawsze). Na Linuksie: `sudo bash voxly-server-install.sh --port 9050 --web`.

## Instalacja

1. Wgraj zawartość folderu na hosting (np. do `/var/www/ts`) i nadaj serwerowi WWW prawo zapisu do `storage/` (`chown -R www-data storage`).
2. Otwórz stronę. Przy pierwszym uruchomieniu panel poprosi o **kod instalacyjny** i nowe hasło do panelu. Kod jest w pliku `storage/setup.code` (np. `cat storage/setup.code` po SSH). Dzięki temu hasła nie ustawi przypadkowa osoba, która pierwsza otworzy stronę.
3. W zakładce **Serwery** kliknij „Dodaj serwer”: adres IP lub domena (np. `127.0.0.1`), port serwera (ten sam co w programie, np. `9050`; przy osobnym `WebPanelPort` wpisz jego) i hasło `WebPanelPassword`. Panel sprawdzi połączenie przed zapisaniem. Kolejne serwery (np. na porcie `9051`) dodajesz tak samo, każdy ze swoim portem i hasłem.

Gdy serwer Voxly stoi na **tym samym komputerze** co panel, użyj `127.0.0.1` (domyślne `WebPanelBind` serwera zadziała). Gdy stoi na **innym**, ustaw w jego `config.json` `WebPanelBind` na adres dostępny z tego hosta i otwórz port w firewallu tylko dla niego (ruch idzie zwykłym HTTP, chyba że serwer stoi za HTTPS i wybierzesz protokół `https`).

### Zapomniane hasło do panelu

Po SSH: `php tools/set-password.php`. Nie dotyka listy serwerów.

### Apache

Wystarczą dołączone pliki `.htaccess` (blokują `src/`, `config/`, `storage/`, `templates/`, `lang/`). Wymagany jest `AllowOverride All` dla katalogu.

### Nginx

```nginx
location ~ ^/(src|config|storage|templates|lang|tools)/ { return 404; }
location = /index.php { include fastcgi_params; fastcgi_param SCRIPT_FILENAME $document_root/index.php; fastcgi_pass unix:/run/php/php8.3-fpm.sock; }
location ~ \.php$ { return 404; }
```

## Bezpieczeństwo

- Hasło panelu jest zapisane jako skrót (`password_hash`) w `storage/panel.json`. Logowanie ma limit nieudanych prób na IP (domyślnie 5 / 10 min) i wylogowanie po bezczynności.
- **Hasła serwerów Voxly są zapisane zaszyfrowane** (libsodium, klucz w `storage/app.key`) w `storage/servers.json`. To chroni przed przypadkowym wyciekiem samego pliku (np. w kopii zapasowej), ale kto ma dostęp do całego katalogu `storage/`, odczyta i klucz, i hasła. Pliki mają prawa 600, a dołączony `.htaccess` blokuje dostęp z sieci. **Nie publikuj katalogu `storage/`.**
- Tokeny **CSRF** na każdym formularzu, cała zawartość jest escapowana, surowa **Content-Security-Policy** (zero skryptów i stylów inline), ciasteczko sesji `HttpOnly` + `SameSite=Strict`.
- Panel łączy się z adresami, które sam wpiszesz, więc dostęp do panelu powinien mieć tylko zaufany administrator. Przekierowania HTTP nie są śledzone.
- Panel ma **pełne uprawnienia Admina** na dodanych serwerach. Zalecane: HTTPS przed panelem, ewentualnie dodatkowe ograniczenie dostępu po IP.

## Struktura

```
index.php            front controller
config/config.php    ustawienia ogólne (język, strefa czasowa, limity)
storage/             dane panelu: panel.json, servers.json, app.key (poza dostępem z sieci)
src/Api/Client.php   klient API panelu serwera Voxly
src/Pages/           moduły (po jednej klasie na stronę)
src/Support/         sesja, CSRF, szyfrowanie, lista serwerów, konto, i18n, widoki...
templates/           widoki PHP
lang/                tłumaczenia pl / en
assets/              CSS, JS, ikona
tools/               check-i18n.php (spójność tłumaczeń), set-password.php (reset hasła)
```

Dodanie własnej strony: klasa w `src/Pages/` (rozszerza `Page`), trasa w `App::ROUTES`, szablon w `templates/`.

## Licencja

Voxly Web to praca pochodna *Maras TS3 Panel* (© 2026 Maras, licencja MIT, patrz `LICENSE.maras`).
Nowe pliki: © 2026 Voxly, licencja MIT. Pełny tekst w `LICENSE`.
