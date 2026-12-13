<?php
/**
 * Voxly Web – front controller.
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
if (PHP_VERSION_ID < 80300) {
    http_response_code(500);
    exit('Voxly Web wymaga PHP 8.3 lub nowszego. Twoja wersja: ' . PHP_VERSION);
}

foreach (['mbstring', 'sodium', 'json'] as $ext) {
    if (!extension_loaded($ext)) {
        http_response_code(500);
        exit('Voxly Web wymaga rozszerzenia PHP: ' . $ext . ' (np. sudo apt install php-' . $ext . ', potem restart Apache/PHP-FPM).');
    }
}

require __DIR__ . '/src/bootstrap.php';

\Voxly\Web\App::run();
