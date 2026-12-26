<?php
/**
 * Lista serwerów Voxly dodanych w panelu (storage/servers.json). Hasło panelu każdego serwera jest zaszyfrowane kluczem storage/app.key.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

final class ServerStore
{
    private const FILE = 'servers.json';
    public const int MAX_SERVERS = 50;

    /** @return array<string, array<string,mixed>> serwery po identyfikatorze, w kolejności dodania */
    public static function all(): array
    {
        $out = [];
        foreach ((array) (Storage::read(self::FILE)['servers'] ?? []) as $s) {
            if (is_array($s) && isset($s['id'])) {
                $out[(string) $s['id']] = $s;
            }
        }
        return $out;
    }

    /** @return array<string,mixed>|null */
    public static function get(string $id): ?array
    {
        return self::all()[$id] ?? null;
    }

    /** Dodaje serwer i zwraca jego identyfikator. */
    public static function add(string $alias, string $host, int $port, string $scheme, string $password): string
    {
        $id = bin2hex(random_bytes(4));
        Storage::update(self::FILE, ['servers' => []], static function (array &$d) use ($id, $alias, $host, $port, $scheme, $password): void {
            $d['servers'][] = [
                'id' => $id, 'alias' => $alias, 'host' => $host, 'port' => $port, 'scheme' => $scheme,
                'pass' => Crypto::encrypt($password), 'added' => time(),
            ];
        });
        return $id;
    }

    /** @param array<string,mixed> $changes alias/host/port/scheme oraz opcjonalnie password (jawne; puste = bez zmiany) */
    public static function update(string $id, array $changes): bool
    {
        return (bool) Storage::update(self::FILE, ['servers' => []], static function (array &$d) use ($id, $changes): bool {
            foreach ($d['servers'] as &$s) {
                if (($s['id'] ?? '') !== $id) {
                    continue;
                }
                foreach (['alias', 'host', 'port', 'scheme'] as $k) {
                    if (array_key_exists($k, $changes)) {
                        $s[$k] = $changes[$k];
                    }
                }
                if (isset($changes['password']) && $changes['password'] !== '') {
                    $s['pass'] = Crypto::encrypt((string) $changes['password']);
                }
                return true;
            }
            return false;
        });
    }

    public static function remove(string $id): bool
    {
        return (bool) Storage::update(self::FILE, ['servers' => []], static function (array &$d) use ($id): bool {
            $before = count($d['servers']);
            $d['servers'] = array_values(array_filter($d['servers'], static fn ($s): bool => ($s['id'] ?? '') !== $id));
            return count($d['servers']) < $before;
        });
    }

    /** @param array<string,mixed> $s */
    public static function url(array $s): string
    {
        return $s['scheme'] . '://' . $s['host'] . ':' . $s['port'];
    }

    /** @param array<string,mixed> $s */
    public static function password(array $s): ?string
    {
        return Crypto::decrypt((string) ($s['pass'] ?? ''));
    }

    /** Sprawdza dane z formularza. Zwraca klucz komunikatu błędu albo null. */
    public static function validate(string $alias, string $host, int $port, string $scheme): ?string
    {
        if (mb_strlen($alias) > 32) {
            return 'srv.err_alias';
        }
        $hostOk = preg_match('/^(\[[0-9A-Fa-f:.]{2,45}\]|[A-Za-z0-9]([A-Za-z0-9.-]{0,251}[A-Za-z0-9])?)$/', $host) === 1;
        if (!$hostOk) {
            return 'srv.err_host';
        }
        if ($port < 1 || $port > 65535) {
            return 'srv.err_port';
        }
        return in_array($scheme, ['http', 'https'], true) ? null : 'srv.err_scheme';
    }
}
