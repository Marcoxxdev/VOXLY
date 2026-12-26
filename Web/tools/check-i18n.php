<?php
/** Sprawdza spójność tłumaczeń: te same klucze w pl i en oraz brak brakujących kluczy używanych w kodzie. Użycie: php tools/check-i18n.php */
declare(strict_types=1);
$root = dirname(__DIR__);
$pl = require $root . '/lang/pl.php';
$en = require $root . '/lang/en.php';
$bad = 0;
foreach (array_diff_key($pl, $en) as $k => $_) { echo "brak w en: $k\n"; $bad++; }
foreach (array_diff_key($en, $pl) as $k => $_) { echo "brak w pl: $k\n"; $bad++; }
$it = new RecursiveIteratorIterator(new RecursiveDirectoryIterator($root, FilesystemIterator::SKIP_DOTS));
foreach ($it as $f) {
    $p = (string) $f;
    if (!str_ends_with($p, '.php') || str_contains($p, '/lang/') || str_contains($p, '/tools/')) { continue; }
    $src = (string) file_get_contents($p);
    if (preg_match_all("/\\bt\\('([a-zA-Z0-9_.]+)'(?!\\s*\\.)/", $src, $m)) {
        foreach ($m[1] as $k) {
            if (!isset($pl[$k])) { echo "użyty, a brak w tłumaczeniu: $k (" . basename($p) . ")\n"; $bad++; }
        }
    }
}
echo $bad === 0 ? "OK: " . count($pl) . " kluczy, spójne.\n" : "Problemy: $bad\n";
exit($bad === 0 ? 0 : 1);
