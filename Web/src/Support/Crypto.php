<?php
/**
 * Szyfrowanie hasła panelu przechowywanego w sesji (libsodium), potrzebnego do cichego ponownego logowania.
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\App;

final class Crypto
{
    private static function key(): string
    {
        $file = App::path('storage/app.key');
        if (!is_file($file)) {
            if (@file_put_contents($file, bin2hex(random_bytes(SODIUM_CRYPTO_SECRETBOX_KEYBYTES)), LOCK_EX) === false) {
                throw new \RuntimeException('Katalog storage/ musi być zapisywalny dla serwera WWW.');
            }
            @chmod($file, 0600);
        }
        $key = hex2bin(trim((string) file_get_contents($file)));
        if ($key === false || strlen($key) !== SODIUM_CRYPTO_SECRETBOX_KEYBYTES) {
            throw new \RuntimeException('Uszkodzony plik storage/app.key – usuń go, zostanie wygenerowany ponownie.');
        }
        return $key;
    }

    public static function encrypt(string $plain): string
    {
        $nonce = random_bytes(SODIUM_CRYPTO_SECRETBOX_NONCEBYTES);
        return base64_encode($nonce . sodium_crypto_secretbox($plain, $nonce, self::key()));
    }

    public static function decrypt(string $encoded): ?string
    {
        $raw = base64_decode($encoded, true);
        if ($raw === false || strlen($raw) <= SODIUM_CRYPTO_SECRETBOX_NONCEBYTES) {
            return null;
        }
        $nonce = substr($raw, 0, SODIUM_CRYPTO_SECRETBOX_NONCEBYTES);
        $plain = sodium_crypto_secretbox_open(substr($raw, SODIUM_CRYPTO_SECRETBOX_NONCEBYTES), $nonce, self::key());
        return $plain === false ? null : $plain;
    }
}
