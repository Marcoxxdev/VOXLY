<?php
/**
 * Voxly Web – jądro aplikacji (konfiguracja, routing, nagłówki).
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
declare(strict_types=1);

namespace Voxly\Web;

use Voxly\Web\Pages\{AccountPage, BansPage, ChannelsPage, ClientsPage, DashboardPage, LoginPage, LogsPage, Page, RanksPage, ServersPage, SettingsPage};
use Voxly\Web\Support\{Auth, Csrf, Flash, I18n, Input, Session, View};

final class App
{
    public const string NAME = 'Voxly Web';
    public const string VERSION = '1.1.1';

    /** @var array<string, mixed> */
    private static array $config = [];

    /** Trasy: nazwa => klasa strony. */
    private const array ROUTES = [
        'login'     => LoginPage::class,
        'dashboard' => DashboardPage::class,
        'clients'   => ClientsPage::class,
        'channels'  => ChannelsPage::class,
        'ranks'     => RanksPage::class,
        'bans'      => BansPage::class,
        'logs'      => LogsPage::class,
        'settings'  => SettingsPage::class,
        'servers'   => ServersPage::class,
        'account'   => AccountPage::class,
    ];

    /** Strony, które działają bez wybranego serwera Voxly. */
    private const array NO_SERVER_ROUTES = ['login', 'servers', 'account'];

    public static function path(string $relative = ''): string
    {
        return dirname(__DIR__) . ($relative === '' ? '' : '/' . ltrim($relative, '/'));
    }

    public static function config(string $key, mixed $default = null): mixed
    {
        $value = self::$config;
        foreach (explode('.', $key) as $part) {
            if (!is_array($value) || !array_key_exists($part, $value)) {
                return $default;
            }
            $value = $value[$part];
        }
        return $value;
    }

    public static function run(): void
    {
        self::$config = require self::path('config/config.php');
        $debug = (bool) self::config('debug', false);
        ini_set('display_errors', $debug ? '1' : '0');
        ini_set('log_errors', '1');
        ini_set('error_log', self::path('storage/error.log'));
        mb_internal_encoding('UTF-8');
        date_default_timezone_set((string) self::config('timezone', 'Europe/Warsaw'));

        self::securityHeaders();
        Session::start();
        I18n::init();

        try {
            self::dispatch();
        } catch (\Throwable $e) {
            error_log((string) $e);
            http_response_code(500);
            View::render('error', [
                'title'   => t('error.title'),
                'message' => $debug ? $e->getMessage() : t('error.internal'),
            ], 'auth');
        }
    }

    private static function dispatch(): void
    {
        $name = preg_replace('/[^a-z]/', '', strtolower((string) ($_GET['p'] ?? 'dashboard'))) ?: 'dashboard';
        if (!isset(self::ROUTES[$name])) {
            $name = 'dashboard';
        }

        if (!Auth::check()) {
            $name = 'login';
        } elseif ($name === 'login' && !Input::isPost()) {
            redirect(url(Auth::active() === null ? 'servers' : 'dashboard'));
        } elseif (!in_array($name, self::NO_SERVER_ROUTES, true) && Auth::active() === null) {
            Flash::add('error', t('srv.none_hint'));   // nic do pokazania, dopóki nie dodasz pierwszego serwera
            redirect(url('servers'));
        }

        if (Input::isPost() && !Csrf::valid()) {
            http_response_code(419);
            View::render('error', [
                'title'   => t('error.title'),
                'message' => t('error.csrf'),
            ], 'auth');
            return;
        }

        $class = self::ROUTES[$name];
        /** @var Page $page */
        $page = new $class($name);
        $page->run();
    }

    private static function securityHeaders(): void
    {
        header("Content-Security-Policy: default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'; form-action 'self'");
        header('X-Content-Type-Options: nosniff');
        header('X-Frame-Options: DENY');
        header('Referrer-Policy: no-referrer');
        header('Cache-Control: no-store');
    }
}
