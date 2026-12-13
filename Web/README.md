# Voxly Web

Panel administracyjny serwera **Voxly** w przeglądarce (PHP 8.3+, bez frameworków, bez bazy danych).
Wygląd i układ aplikacji na bazie *Maras TS3 Panel* (MIT, © 2026 Maras), w niebieskim motywie Voxly. Wersja **1.0.0**.

Panel działa **po stronie serwera WWW**: PHP łączy się z panelem serwera Voxly (`http://127.0.0.1:PORT`), a przeglądarka rozmawia tylko z tą aplikacją przez zwykły HTTPS z Twojego Apache/nginx. Nie potrzeba `ProxyPass`, certyfikatu na porcie panelu ani otwierania go w firewallu.

## Co potrafi

| Moduł | Funkcje |
|---|---|
| **Przegląd** | online / limit, liczba kanałów i rang, czas pracy, drzewo kanałów i osób na żywo |
| **Klienci** | osoby online (przenoszenie, do Lobby, rozłączenie, ban, ranga) oraz cały rejestr klientów (ranga, ban/odban, usuwanie) |
| **Kanały** | tworzenie, edycja (nazwa, kolor, hasło, dostęp dla rang), usuwanie, kolejność (przeciąganie lub strzałki) |
| **Rangi** | własne rangi (do 5) z uprawnieniami i kolorem, wbudowane User / Channel Admin / Admin |
| **Bany** | lista zbanowanych, odbanowanie, usuwanie z rejestru |
| **Dziennik** | wejścia i wyjścia z serwera, filtr i szukajka |
| **Ustawienia** | nazwa listy kanałów, limit osób, hasło wejścia na serwer |

Języki: polski i angielski (przełącznik w nagłówku).

## Wymagania

- Serwer Voxly **2.7.0 lub nowszy** (zalecany **2.7.1**: dopiero on pokazuje przyciski bana i rangi na liście osób online; w zakładce „Wszyscy klienci” działają zawsze) z włączonym panelem WWW (config.json: `WebPanelPort`, `WebPanelBind`, `WebPanelPassword` min. 8 znaków).
  Na Linuksie: `sudo bash voxly-server-install.sh --port 9050 --web 8080`.
- Hosting z **PHP 8.3+** (rozszerzenia `mbstring`, `sodium`; `curl` zalecany, bez niego użyty zostanie `allow_url_fopen`).
- Prawo zapisu do katalogu `storage/` dla serwera WWW.

## Instalacja (3 kroki)

1. Wgraj zawartość folderu na hosting (np. do `/var/www/ts`).
2. Nadaj serwerowi WWW prawo zapisu do `storage/` (`chown -R www-data storage`).
3. Edytuj `config/config.php`: wpisz w `servers` adres panelu serwera Voxly (`http://127.0.0.1:8080`).

Otwórz stronę i zaloguj się hasłem **WebPanelPassword** z `config.json` serwera Voxly. To inne hasło niż hasło administratora w programie.

### Apache

Wystarczą dołączone pliki `.htaccess` (blokują `src/`, `config/`, `storage/`, `templates/`, `lang/`). Strona i API są pod jednym adresem HTTPS, więc nic więcej nie trzeba.

### Nginx

```nginx
location ~ ^/(src|config|storage|templates|lang|tools)/ { return 404; }
location = /index.php { include fastcgi_params; fastcgi_param SCRIPT_FILENAME $document_root/index.php; fastcgi_pass unix:/run/php/php8.3-fpm.sock; }
location ~ \.php$ { return 404; }
```

## Bezpieczeństwo

- Hasło panelu jest trzymane tylko w sesji, **zaszyfrowane** (libsodium, klucz w `storage/app.key`). Służy do cichego ponownego logowania, gdy sesja w panelu serwera wygaśnie.
- Tokeny **CSRF** na każdym formularzu, cała zawartość jest escapowana, surowa **Content-Security-Policy** (zero skryptów i stylów inline), ciasteczko sesji `HttpOnly` + `SameSite=Strict`.
- Limit nieudanych logowań na IP (domyślnie 5 / 10 min), wylogowanie po bezczynności. Prawdziwy adres osoby jest przekazywany do panelu serwera Voxly, który ma własną blokadę.
- Panel ma **pełne uprawnienia Admina** na serwerze Voxly. Zalecane: HTTPS, ewentualnie dodatkowe ograniczenie dostępu po IP lub hasłem HTTP.
- **Nie publikuj** katalogu `storage/` (zawiera klucz aplikacji). Dołączony `.htaccess` go blokuje.

## Struktura

```
index.php            front controller
config/config.php    ustawienia (adresy serwerów Voxly)
src/Api/Client.php   klient API panelu serwera Voxly
src/Pages/           moduły (po jednej klasie na stronę)
src/Support/         sesja, CSRF, szyfrowanie, i18n, widoki...
templates/           widoki PHP
lang/                tłumaczenia pl / en
assets/              CSS, JS, ikona
tools/check-i18n.php sprawdza spójność tłumaczeń
```

Dodanie własnej strony: klasa w `src/Pages/` (rozszerza `Page`), trasa w `App::ROUTES`, szablon w `templates/`.

## Licencja

Voxly Web to praca pochodna *Maras TS3 Panel* (© 2026 Maras, licencja MIT, patrz `LICENSE.maras`).
Nowe pliki: © 2026 Voxly, licencja MIT. Pełny tekst w `LICENSE`.
