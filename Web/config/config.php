<?php
/**
 * Voxly Web: konfiguracja.
 *
 * Serwery Voxly dodajesz w samym panelu (zakładka Serwery): adres IP lub domena i port serwera (ten sam co w programie, panel słucha po TCP na tym porcie;
 * przy osobnym WebPanelPort w config.json serwera wpisz ten port) oraz hasło panelu (WebPanelPassword). Lista zapisuje się w storage/servers.json, a hasła są szyfrowane.
 * Hasło do samego panelu ustawiasz przy pierwszym uruchomieniu (kod instalacyjny jest w pliku storage/setup.code).
 */
declare(strict_types=1);

return [
    'language'        => 'pl',   // pl | en
    'timezone'        => 'Europe/Warsaw',
    'session_timeout' => 30,     // minuty bezczynności do wylogowania (0 = wyłączone)
    'connect_timeout' => 5,      // sekundy
    'refresh_seconds' => 10,     // auto-odświeżanie podglądu na żywo (0 = wyłączone)
    'login_attempts'  => 5,      // maks. nieudanych logowań z jednego IP ...
    'login_window'    => 600,    // ... w ciągu tylu sekund
    'debug'           => false,  // true = pokazuj szczegóły błędów PHP
];
