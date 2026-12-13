<?php
/**
 * Tłumaczenia (pl / en).
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\App;

final class I18n
{
    public const array LANGUAGES = ['pl' => 'Polski', 'en' => 'English'];

    private static string $lang = 'pl';
    /** @var array<string, string> */
    private static array $strings = [];

    public static function init(): void
    {
        $wanted = $_GET['lang'] ?? null;
        if (is_string($wanted) && isset(self::LANGUAGES[$wanted])) {
            $_SESSION['lang'] = $wanted;
        }
        $lang = $_SESSION['lang'] ?? (string) App::config('language', 'pl');
        self::$lang = isset(self::LANGUAGES[$lang]) ? $lang : 'pl';
        self::$strings = require App::path('lang/' . self::$lang . '.php');
    }

    public static function lang(): string
    {
        return self::$lang;
    }

    public static function has(string $key): bool
    {
        return isset(self::$strings[$key]);
    }

    public static function get(string $key, string|int|float ...$args): string
    {
        $text = self::$strings[$key] ?? $key;
        return $args === [] ? $text : vsprintf($text, $args);
    }
}
