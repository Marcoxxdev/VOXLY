<?php
/**
 * Logowanie hasłem panelu Voxly (WebPanelPassword) i dostęp do klienta API dla bieżącej sesji.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\Api\{ApiException, Client};
use Voxly\Web\App;

final class Auth
{
    private static ?Client $client = null;

    public static function check(): bool
    {
        $auth = $_SESSION['auth'] ?? null;
        if (!is_array($auth)) {
            return false;
        }
        $ttl = (int) App::config('session_timeout', 30) * 60;
        if ($ttl > 0 && time() - (int) ($auth['last'] ?? 0) > $ttl) {
            self::logout();
            Flash::add('error', t('login.expired'));
            return false;
        }
        $_SESSION['auth']['last'] = time();
        return true;
    }

    public static function attempt(int $serverIndex, string $password): void
    {
        $client = self::make($serverIndex);
        $token = $client->login($password);
        session_regenerate_id(true);
        $_SESSION['auth'] = [
            'server' => $serverIndex,
            'token'  => $token,
            'pass'   => Crypto::encrypt($password),
            'last'   => time(),
        ];
        self::$client = $client;
        self::watchExpiry($client);
    }

    public static function logout(): void
    {
        if (isset($_SESSION['auth']['token']) && is_array($_SESSION['auth'])) {
            try {
                self::api()->logout();
            } catch (\Throwable) {
                // i tak czyścimy sesję
            }
        }
        self::$client = null;
        $_SESSION = [];
        session_regenerate_id(true);
    }

    public static function serverIndex(): int
    {
        return (int) ($_SESSION['auth']['server'] ?? 0);
    }

    public static function serverAlias(): string
    {
        return (string) App::config('servers.' . self::serverIndex() . '.alias', 'Voxly');
    }

    public static function serverUrl(): string
    {
        return (string) App::config('servers.' . self::serverIndex() . '.url', '');
    }

    public static function api(): Client
    {
        if (self::$client === null) {
            $auth = $_SESSION['auth'] ?? null;
            if (!is_array($auth)) {
                throw new ApiException('Unauthorized', 401);
            }
            $client = self::make((int) $auth['server']);
            $client->setToken((string) $auth['token']);
            self::watchExpiry($client);
            self::$client = $client;
        }
        return self::$client;
    }

    private static function make(int $index): Client
    {
        $url = App::config("servers.{$index}.url");
        if (!is_string($url) || !preg_match('#^https?://#i', $url)) {
            throw new ApiException('BadServer');
        }
        $ip = (string) ($_SERVER['REMOTE_ADDR'] ?? '');
        return new Client($url, (float) App::config('connect_timeout', 5), filter_var($ip, FILTER_VALIDATE_IP) !== false ? $ip : '');
    }

    /** Gdy sesja w panelu Voxly wygaśnie (8 h bezczynności), logujemy się po cichu zapamiętanym (zaszyfrowanym) hasłem. */
    private static function watchExpiry(Client $client): void
    {
        $client->onExpired(static function () use ($client): string {
            $password = Crypto::decrypt((string) ($_SESSION['auth']['pass'] ?? ''));
            if ($password === null) {
                self::logout();
                throw new ApiException('Unauthorized', 401);
            }
            $token = $client->login($password);
            $_SESSION['auth']['token'] = $token;
            return $token;
        });
    }
}
