<?php
/**
 * Formatowanie wartości do wyświetlenia.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

final class Format
{
    /** Czas trwania z sekund, np. "2d 3g 5m". */
    public static function duration(int|string $seconds): string
    {
        $s = max(0, (int) $seconds);
        $d = intdiv($s, 86400);
        $h = intdiv($s % 86400, 3600);
        $m = intdiv($s % 3600, 60);
        $parts = [];
        if ($d > 0) {
            $parts[] = $d . t('unit.d');
        }
        if ($h > 0 || $d > 0) {
            $parts[] = $h . t('unit.h');
        }
        $parts[] = $m . t('unit.m');
        return implode(' ', $parts);
    }

    /** Data i godzina z uniksowego znacznika czasu (w strefie z konfiguracji). */
    public static function date(int|string $ts): string
    {
        $t = (int) $ts;
        return $t > 0 ? date('Y-m-d H:i', $t) : '—';
    }

    /** Poprawny kolor #rrggbb albo wartość domyślna (kolory przychodzą z serwera, ale trafiają do atrybutu style). */
    public static function color(string $value, string $default = '#8d95a8'): string
    {
        return preg_match('/^#[0-9a-fA-F]{6}$/', $value) === 1 ? $value : $default;
    }
}
