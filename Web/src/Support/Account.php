<?php
/**
 * Konto panelu: jedno hasło administratora panelu (storage/panel.json). Pierwsze uruchomienie wymaga kodu z pliku storage/setup.code,
 * żeby hasło nie mógł ustawić ktoś, kto przypadkiem pierwszy otworzy stronę.
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\App;

final class Account
{
    private const FILE = 'panel.json';
    public const int MIN_PASSWORD = 8;

    public static function isSetUp(): bool
    {
        return (string) (Storage::read(self::FILE)['password_hash'] ?? '') !== '';
    }

    private static function codeFile(): string
    {
        return App::path('storage/setup.code');
    }

    /** Kod instalacyjny (tworzony przy pierwszym wejściu). */
    public static function ensureSetupCode(): void
    {
        if (!is_file(self::codeFile())) {
            if (@file_put_contents(self::codeFile(), bin2hex(random_bytes(8)) . "\n", LOCK_EX) === false) {
                throw new \RuntimeException('Katalog storage/ musi być zapisywalny dla serwera WWW.');
            }
            @chmod(self::codeFile(), 0600);
        }
    }

    public static function setUp(string $code, string $password): bool
    {
        if (self::isSetUp() || !is_file(self::codeFile())) {
            return false;
        }
        if (!hash_equals(trim((string) file_get_contents(self::codeFile())), trim($code))) {
            return false;
        }
        self::setPassword($password);
        @unlink(self::codeFile());
        return true;
    }

    public static function verify(string $password): bool
    {
        $hash = (string) (Storage::read(self::FILE)['password_hash'] ?? '');
        return $hash !== '' && password_verify($password, $hash);
    }

    public static function setPassword(string $password): void
    {
        Storage::write(self::FILE, ['password_hash' => password_hash($password, PASSWORD_DEFAULT), 'changed' => time()]);
    }
}
