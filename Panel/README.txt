VOXLY - panel WWW (samodzielna strona), wersja 1.0.0
=======================================================

To sama strona do zarządzania serwerami Voxly z przeglądarki: kanały, użytkownicy online,
klienci (rangi, ban), rangi z uprawnieniami, dziennik i ustawienia serwera. Możesz dodać
kilka serwerów i przełączać je jednym kliknięciem. Polski i angielski.

Strona nie ma własnego backendu ani bazy: łączy się bezpośrednio z panelem każdego serwera
(adres serwera + jego hasło panelu). Zawiera 4 pliki: index.html, app.js, style.css, favicon.svg.
Nie ładuje nic z internetu.


WYMAGANIA
---------
- Serwery Voxly w wersji 2.7.0 lub nowszej z WŁĄCZONYM panelem WWW. W config.json serwera:
      "WebPanelPort": 8080,
      "WebPanelBind": "127.0.0.1",
      "WebPanelPassword": "co-najmniej-8-znakow"
  (albo instalatorem serwera: sudo bash voxly-server-install.sh --port 9050 --web 8080)
- Adres panelu serwera musi być osiągalny z przeglądarki, w której otwierasz tę stronę.
  Domyślnie panel serwera słucha tylko lokalnie (127.0.0.1), więc do pracy z tej strony
  udostępnij go przez reverse proxy z HTTPS (Caddy/nginx), np. https://voxly1.example.com
  -> 127.0.0.1:8080, albo przez tunel SSH (ssh -L 8080:127.0.0.1:8080 uzytkownik@serwer
  i adres http://127.0.0.1:8080).


JAK URUCHOMIĆ STRONĘ
--------------------
1. Test lokalny: dwuklik na index.html albo w tym folderze: python3 -m http.server 8000
   i adres http://127.0.0.1:8000
2. Stały hosting: skopiuj 4 pliki na dowolny hosting statyczny (nginx, Caddy, Apache, GitHub Pages,
   Netlify itp.). Gotowe przykłady z nagłówkami bezpieczeństwa: nginx.example.conf, Caddyfile.example.

Przy pierwszym wejściu zobaczysz ekran powitalny: kliknij "Dodaj serwer", wpisz adres panelu
(np. https://voxly1.example.com albo http://1.2.3.4:8080), potem zaloguj się hasłem panelu tego serwera.
Kolejne serwery dodajesz w zakładce "Serwery" albo w przełączniku u góry.

Uwaga HTTPS: strona otwarta przez HTTPS nie połączy się z panelem po zwykłym HTTP (przeglądarka to
blokuje). Jeśli hostujesz stronę przez HTTPS, wszystkie serwery dodawaj jako adresy https://.
Strona otwarta lokalnie (index.html z dysku albo http://127.0.0.1:8000) może łączyć się z http:// i https://.


BEZPIECZEŃSTWO
--------------
- Strona zapisuje w przeglądarce tylko listę adresów serwerów (localStorage). Hasło nigdy nie jest
  zapisywane. Token sesji leży w sessionStorage i znika po zamknięciu karty; wygasa też po 8 godzinach
  bezczynności i po wylogowaniu.
- Panel serwera ma pełne uprawnienia Admina na tym serwerze. Nie wystawiaj go do internetu bez HTTPS
  (reverse proxy). Po 5 błędnych hasłach serwer blokuje dany adres na 5 minut.
- Serwery przyjmują żądania z dowolnej strony (CORS), bo autoryzacja jest tokenem w nagłówku, a nie
  ciasteczkiem. Sam fakt, że ktoś zna adres tej strony, niczego nie daje: bez hasła panelu serwera
  nie zrobi nic.
- Nicki i nazwy są wyświetlane wyłącznie jako zwykły tekst (brak możliwości wstrzyknięcia kodu).
- Jeśli hostujesz stronę publicznie, ustaw nagłówki z przykładów (CSP, nosniff, X-Frame-Options).


ROZWIĄZYWANIE PROBLEMÓW (komunikaty przy logowaniu)
---------------------------------------------------
Strona sama rozpoznaje przyczynę błędu połączenia i podaje ją w komunikacie. PORT poniżej to
"WebPanelPort" z config.json serwera (port TCP panelu, a NIE port UDP serwera głosowego).

- "Nie można połączyć się z ADRES": nic nie odpowiada pod tym adresem. Na serwerze sprawdź:
      sudo ss -ltn | grep PORT                        (ma być LISTEN)
      curl -i http://127.0.0.1:PORT/api/status         (ma zwrócić 401 i {"error":"Unauthorized"})
      journalctl -u voxly-PORT | grep -i panel         (ma być "Panel WWW działa na TCP ...")
  Panel jest domyślnie wyłączony: ustaw WebPanelPort i WebPanelPassword (min. 8 znaków) w
  config.json i zrestartuj usługę. Otwórz port TCP w firewallu (sudo ufw allow PORT/tcp).
- "Panel tego serwera słucha tylko lokalnie": WebPanelBind = 127.0.0.1 (domyślnie) przyjmuje tylko
  połączenia z samego serwera. Użyj tunelu SSH, reverse proxy z HTTPS albo ustaw WebPanelBind na
  0.0.0.0 (tylko z HTTPS przed panelem). Ten komunikat wymaga serwera w wersji 2.7.0 lub nowszej;
  starszy serwer odpowie komunikatem "odpowiada, ale przeglądarka nie może odczytać odpowiedzi".
- "odpowiada, ale przeglądarka nie może odczytać odpowiedzi": to nie jest adres panelu Voxly
  (np. port UDP serwera), serwer jest starszy niż 2.7.0 albo reverse proxy zjada nagłówki.
- "odpowiada inna usługa (HTTP ...)": pod tym adresem działa coś innego niż panel Voxly.
- "Ta strona jest otwarta przez HTTPS, a ADRES to zwykły HTTP": przeglądarka blokuje taki ruch.
  Użyj adresu https:// albo otwórz stronę lokalnie (index.html z dysku).

AKTUALIZACJA
------------
Podmień 4 pliki na nowe. Numer wersji strony widać u góry obok napisu VOXLY.
Ta sama strona jest też wbudowana w serwer Voxly (otwierasz ją wtedy pod adresem panelu serwera).
