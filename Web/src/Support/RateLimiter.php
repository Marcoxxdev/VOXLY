<?php
/**
 * Limit nieudanych logowań (na IP).
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\App;

final class RateLimiter
{
    private static function file(): string
    {
        return App::path('storage/login_attempts.json');
    }

    private static function key(): string
    {
        return hash('sha256', $_SERVER['REMOTE_ADDR'] ?? 'unknown');
    }

    /** @return array<string, list<int>> */
    private static function load(): array
    {
        $json = @file_get_contents(self::file());
        $data = is_string($json) && json_validate($json) ? json_decode($json, true) : [];
        return is_array($data) ? $data : [];
    }

    /** @param list<int> $hits @return list<int> */
    private static function fresh(array $hits): array
    {
        $since = time() - (int) App::config('login_window', 600);
        return array_values(array_filter($hits, static fn (int $t): bool => $t >= $since));
    }

    public static function blocked(): bool
    {
        return count(self::fresh(self::load()[self::key()] ?? [])) >= (int) App::config('login_attempts', 5);
    }

    public static function fail(): void
    {
        $data = self::load();
        $data[self::key()] = [...self::fresh($data[self::key()] ?? []), time()];
        foreach ($data as $k => $list) {
            $data[$k] = self::fresh($list);
            if ($data[$k] === []) {
                unset($data[$k]);
            }
        }
        @file_put_contents(self::file(), json_encode($data), LOCK_EX);
    }

    public static function clear(): void
    {
        $data = self::load();
        unset($data[self::key()]);
        @file_put_contents(self::file(), json_encode($data), LOCK_EX);
    }
}
