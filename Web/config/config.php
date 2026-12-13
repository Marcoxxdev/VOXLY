<?php
/**
 * Voxly Web – konfiguracja.
 *
 * Panel łączy się z panelem serwera Voxly po stronie serwera WWW (PHP), więc przeglądarka rozmawia tylko z tą aplikacją
 * (zwykły HTTPS z Twojego Apache/nginx, bez reverse proxy do portu panelu i bez problemów z mieszaniem HTTP/HTTPS).
 *
 * Po stronie serwera Voxly włącz panel w config.json:
 *   "WebPanelPort": 8080, "WebPanelBind": "127.0.0.1", "WebPanelPassword": "co-najmniej-8-znakow"
 * (albo instalatorem Linux: sudo bash voxly-server-install.sh --port 9050 --web 8080).
 * Logujesz się tutaj hasłem WebPanelPassword.
 */
declare(strict_types=1);

return [
    // Lista serwerów Voxly. url = adres panelu serwera (port TCP z WebPanelPort), np. http://127.0.0.1:8080
    // Gdy serwer Voxly stoi na innej maszynie, ustaw w jego config.json WebPanelBind na adres dostępny z tego hostingu
    // i ogranicz dostęp do portu firewallem (ruch między PHP a panelem idzie zwykłym HTTP).
    'servers' => [
        ['alias' => 'Voxly', 'url' => 'http://127.0.0.1:8080'],
        // ['alias' => 'Drugi serwer', 'url' => 'http://10.0.0.5:8080'],
    ],

    'language'        => 'pl',   // pl | en
    'timezone'        => 'Europe/Warsaw',
    'session_timeout' => 30,     // minuty bezczynności do wylogowania (0 = wyłączone)
    'connect_timeout' => 5,      // sekundy
    'refresh_seconds' => 10,     // auto-odświeżanie podglądu na żywo (0 = wyłączone)
    'login_attempts'  => 5,      // maks. nieudanych logowań z jednego IP ...
    'login_window'    => 600,    // ... w ciągu tylu sekund
    'debug'           => false,  // true = pokazuj szczegóły błędów PHP
];
