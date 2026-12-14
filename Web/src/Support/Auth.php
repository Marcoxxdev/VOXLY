<?php
/**
 * Logowanie do panelu (jedno hasło), wybór aktywnego serwera Voxly i klienci API z tokenami zapamiętanymi w sesji.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\Api\{ApiException, Client};
use Voxly\Web\App;

final class Auth
{
    /** @var array<string, Client> */
    private static array $clients = [];

    // ---------- panel ----------

    public static function check(): bool
    {
        if (empty($_SESSION['panel'])) {
            return false;
        }
        $ttl = (int) App::config('session_timeout', 30) * 60;
        if ($ttl > 0 && time() - (int) ($_SESSION['last'] ?? 0) > $ttl) {
            self::logout();
            Flash::add('error', t('login.expired'));
            return false;
        }
        $_SESSION['last'] = time();
        return true;
    }

    /** Wchodzi do panelu po poprawnym haśle (sesja jest odnawiana). */
    public static function enter(): void
    {
        session_regenerate_id(true);
        $_SESSION = ['panel' => true, 'last' => time()];
        self::$clients = [];
        $servers = ServerStore::all();
        if ($servers !== []) {
            $_SESSION['srv'] = (string) array_key_first($servers);
        }
    }

    public static function logout(): void
    {
        foreach (($_SESSION['tokens'] ?? []) as $id => $token) {
            $server = ServerStore::get((string) $id);
            if ($server !== null) {
                try {
                    $client = self::make($server);
                    $client->setToken((string) $token);
                    $client->logout();   // zwalnia sesję w panelu serwera Voxly
                } catch (\Throwable) {
                    // nieosiągalny serwer: sesja po jego stronie wygaśnie sama
                }
            }
        }
        self::$clients = [];
        $_SESSION = [];
        session_regenerate_id(true);
    }

    // ---------- serwery ----------

    /** @return array<string, array<string,mixed>> */
    public static function servers(): array
    {
        return ServerStore::all();
    }

    /** Aktywny serwer (z sesji; gdy go już nie ma, pierwszy z listy) albo null, gdy nie dodano żadnego. */
    public static function active(): ?array
    {
        $servers = ServerStore::all();
        $id = (string) ($_SESSION['srv'] ?? '');
        if (!isset($servers[$id])) {
            $id = (string) (array_key_first($servers) ?? '');
            if ($id === '') {
                unset($_SESSION['srv']);
                return null;
            }
            $_SESSION['srv'] = $id;
        }
        return $servers[$id];
    }

    public static function select(string $id): bool
    {
        if (ServerStore::get($id) === null) {
            return false;
        }
        $_SESSION['srv'] = $id;
        return true;
    }

    public static function alias(): string
    {
        return (string) (self::active()['alias'] ?? '');
    }

    public static function url(): string
    {
        $s = self::active();
        return $s === null ? '' : ServerStore::url($s);
    }

    /** Klient API aktywnego serwera (loguje się hasłem zapisanego serwera przy pierwszym użyciu w sesji). */
    public static function api(): Client
    {
        $server = self::active();
        if ($server === null) {
            throw new ApiException('NoServer');
        }
        return self::apiFor($server);
    }

    /** @param array<string,mixed> $server */
    public static function apiFor(array $server): Client
    {
        $id = (string) $server['id'];
        if (isset(self::$clients[$id])) {
            return self::$clients[$id];
        }
        $client = self::make($server);
        $token = (string) ($_SESSION['tokens'][$id] ?? '');
        if ($token !== '') {
            $client->setToken($token);
        } else {
            self::login($client, $server);
        }
        $client->onExpired(static function () use ($client, $server): string {
            return self::login($client, $server);   // sesja w panelu Voxly wygasła: logujemy się po cichu raz jeszcze
        });
        return self::$clients[$id] = $client;
    }

    /** Sprawdza adres i hasło serwera bez zapisywania czegokolwiek. Zwraca status serwera (wersja, online, limit). @return array<string,mixed> */
    public static function probe(string $scheme, string $host, int $port, string $password): array
    {
        $client = self::makeUrl($scheme . '://' . $host . ':' . $port);
        $client->login($password);
        try {
            $status = $client->get('status');
        } finally {
            $client->logout();
        }
        return $status;
    }

    /** @param array<string,mixed> $server */
    private static function login(Client $client, array $server): string
    {
        $password = ServerStore::password($server);
        if ($password === null) {
            throw new ApiException('BadPassword');
        }
        $token = $client->login($password);
        $_SESSION['tokens'][(string) $server['id']] = $token;
        return $token;
    }

    /** @param array<string,mixed> $server */
    private static function make(array $server): Client
    {
        return self::makeUrl(ServerStore::url($server));
    }

    private static function makeUrl(string $url): Client
    {
        $ip = (string) ($_SERVER['REMOTE_ADDR'] ?? '');
        return new Client($url, (float) App::config('connect_timeout', 5), filter_var($ip, FILTER_VALIDATE_IP) !== false ? $ip : '');
    }
}
