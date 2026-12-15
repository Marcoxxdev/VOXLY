<?php
/**
 * Reset hasła do panelu z linii poleceń (np. po SSH): php tools/set-password.php
 * Ustawia nowe hasło w storage/panel.json, nie dotyka listy serwerów.
 */
declare(strict_types=1);

if (PHP_SAPI !== 'cli') {
    exit("Uruchom z linii poleceń: php tools/set-password.php\n");
}
require dirname(__DIR__) . '/src/bootstrap.php';

use Voxly\Web\Support\Account;

fwrite(STDOUT, "Nowe hasło do panelu (min. " . Account::MIN_PASSWORD . " znaków): ");
if (function_exists('shell_exec') && stripos(PHP_OS, 'WIN') !== 0) { @shell_exec('stty -echo'); }
$one = trim((string) fgets(STDIN));
fwrite(STDOUT, "\nPowtórz hasło: ");
$two = trim((string) fgets(STDIN));
if (function_exists('shell_exec') && stripos(PHP_OS, 'WIN') !== 0) { @shell_exec('stty echo'); }
fwrite(STDOUT, "\n");

if ($one !== $two) { exit("Hasła nie są takie same.\n"); }
if (strlen($one) < Account::MIN_PASSWORD) { exit("Hasło jest za krótkie.\n"); }
Account::setPassword($one);
@unlink(dirname(__DIR__) . '/storage/setup.code');
echo "Hasło do panelu zostało ustawione.\n";
