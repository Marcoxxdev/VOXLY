<?php
/**
 * Pliki JSON w storage/: odczyt, atomowy zapis (plik tymczasowy + rename, prawa 600) i modyfikacja pod blokadą.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\App;

final class Storage
{
    private static function path(string $name): string
    {
        return App::path('storage/' . $name);
    }

    /** @param array<string,mixed> $default @return array<string,mixed> */
    public static function read(string $name, array $default = []): array
    {
        $file = self::path($name);
        if (!is_file($file)) {
            return $default;
        }
        $data = json_decode((string) file_get_contents($file), true);
        return is_array($data) ? $data : $default;
    }

    /** @param array<string,mixed> $data */
    public static function write(string $name, array $data): void
    {
        $file = self::path($name);
        $tmp = $file . '.' . bin2hex(random_bytes(4)) . '.tmp';
        $json = json_encode($data, JSON_PRETTY_PRINT | JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR);
        if (@file_put_contents($tmp, $json, LOCK_EX) === false) {
            throw new \RuntimeException('Katalog storage/ musi być zapisywalny dla serwera WWW.');
        }
        @chmod($tmp, 0600);
        if (!@rename($tmp, $file)) {
            @unlink($tmp);
            throw new \RuntimeException('Nie można zapisać pliku storage/' . $name . '.');
        }
    }

    /**
     * Czyta plik, wywołuje $change(&$data) i zapisuje wynik, wszystko pod wspólną blokadą (bez wyścigów przy równoległych żądaniach).
     * @param array<string,mixed> $default @param callable(array<string,mixed>&): mixed $change
     */
    public static function update(string $name, array $default, callable $change): mixed
    {
        $lock = fopen(self::path($name . '.lock'), 'c');
        if ($lock === false) {
            throw new \RuntimeException('Katalog storage/ musi być zapisywalny dla serwera WWW.');
        }
        try {
            flock($lock, LOCK_EX);
            $data = self::read($name, $default);
            $result = $change($data);
            self::write($name, $data);
            return $result;
        } finally {
            flock($lock, LOCK_UN);
            fclose($lock);
        }
    }
}
