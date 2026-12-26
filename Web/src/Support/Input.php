<?php
/**
 * Bezpieczny dostęp do danych żądania.
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

final class Input
{
    public static function isPost(): bool
    {
        return ($_SERVER['REQUEST_METHOD'] ?? 'GET') === 'POST';
    }

    private static function raw(string $key): mixed
    {
        return $_POST[$key] ?? $_GET[$key] ?? null;
    }

    public static function str(string $key, string $default = ''): string
    {
        $v = self::raw($key);
        return is_string($v) ? trim($v) : $default;
    }

    /** Wersja bez przycinania białych znaków (np. hasła, wiadomości). */
    public static function text(string $key, string $default = ''): string
    {
        $v = self::raw($key);
        return is_string($v) ? $v : $default;
    }

    public static function int(string $key, int $default = 0): int
    {
        $v = self::raw($key);
        return is_string($v) && preg_match('/^-?\d{1,12}$/', trim($v)) ? (int) $v : $default;
    }

    public static function bool(string $key): bool
    {
        return in_array(self::raw($key), ['1', 'on', 'true', 1, true], true);
    }

    /** Lista liczb całkowitych z pola tablicowego (np. name="access[]"). @return list<int> */
    public static function ints(string $key): array
    {
        $v = self::raw($key);
        if (!is_array($v)) {
            return [];
        }
        $out = [];
        foreach ($v as $item) {
            if (is_string($item) && preg_match('/^\d{1,6}$/', $item)) {
                $out[] = (int) $item;
            }
        }
        return $out;
    }
}
