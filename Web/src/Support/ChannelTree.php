<?php
/**
 * Drzewo do podglądu na żywo: kanały w kolejności serwera, a pod nimi osoby.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

final class ChannelTree
{
    /**
     * @param list<array<string,mixed>> $channels
     * @param list<array<string,mixed>> $users
     * @return list<array{channel: array<string,mixed>, users: list<array<string,mixed>>}>
     */
    public static function build(array $channels, array $users): array
    {
        $byChannel = [];
        foreach ($users as $u) {
            $byChannel[(int) ($u['channelId'] ?? 0)][] = $u;
        }
        $rows = [];
        foreach ($channels as $ch) {
            $rows[] = ['channel' => $ch, 'users' => $byChannel[(int) $ch['id']] ?? []];
        }
        return $rows;
    }
}
