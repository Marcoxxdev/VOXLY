<?php
/**
 * Ranga po numerze: User (0), Channel Admin (1), Admin (2) i własne rangi (3-7) z kolorami.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

final class Ranks
{
    public const int USER = 0;
    public const int CHANNEL_ADMIN = 1;
    public const int ADMIN = 2;

    /**
     * @param list<array<string,mixed>> $custom własne rangi z API (/ranks → custom)
     * @return array<int, array{name:string, color:string, custom:bool, perms:int}>
     */
    public static function map(array $custom): array
    {
        $map = [
            self::USER          => ['name' => 'User', 'color' => '#8d95a8', 'custom' => false, 'perms' => 0],
            self::CHANNEL_ADMIN => ['name' => 'Channel Admin', 'color' => '#a78bfa', 'custom' => false, 'perms' => 0],
            self::ADMIN         => ['name' => 'Admin', 'color' => '#3b82f6', 'custom' => false, 'perms' => 511],
        ];
        foreach ($custom as $r) {
            $map[(int) $r['id']] = [
                'name'   => (string) $r['name'],
                'color'  => Format::color((string) ($r['color'] ?? '')),
                'custom' => true,
                'perms'  => (int) ($r['perms'] ?? 0),
            ];
        }
        return $map;
    }
}
