<?php
/**
 * Funkcje pomocnicze dostępne w szablonach.
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
declare(strict_types=1);

use Voxly\Web\App;
use Voxly\Web\Support\{Csrf, Format, I18n, View};

/** Escapowanie HTML. */
function e(mixed $value): string
{
    return htmlspecialchars((string) $value, ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');
}

/** Tłumaczenie. */
function t(string $key, string|int|float ...$args): string
{
    return I18n::get($key, ...$args);
}

/** Adres wewnętrzny (surowy – przy wypisywaniu użyj e()). */
function url(string $page, array $params = []): string
{
    return 'index.php?' . http_build_query(['p' => $page] + array_filter($params, static fn ($v) => $v !== null && $v !== ''));
}

function redirect(string $to): never
{
    header('Location: ' . preg_replace('/[\x00-\x1F\x7F]/', '', $to));
    exit;
}

function csrf_field(): string
{
    return Csrf::field();
}

function duration(int|string $s): string
{
    return Format::duration($s);
}

/** Data i godzina z uniksowego znacznika czasu. */
function dt(int|string $ts): string
{
    return Format::date($ts);
}

/** Wartość z tablicy rekordu (zawsze string). */
function v(array $row, string $key, string $default = ''): string
{
    return isset($row[$key]) ? (string) $row[$key] : $default;
}

/** Ikona SVG (inline, bez zewnętrznych zasobów). */
function icon(string $name, int $size = 18): string
{
    static $paths = [
        'dashboard' => '<rect x="3" y="3" width="7" height="9" rx="1.5"/><rect x="14" y="3" width="7" height="5" rx="1.5"/><rect x="14" y="12" width="7" height="9" rx="1.5"/><rect x="3" y="16" width="7" height="5" rx="1.5"/>',
        'server'    => '<rect x="3" y="4" width="18" height="6" rx="2"/><rect x="3" y="14" width="18" height="6" rx="2"/><path d="M7 7h.01M7 17h.01"/>',
        'users'     => '<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75"/>',
        'user'      => '<path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>',
        'channel'   => '<path d="M4 9h16M4 15h16M10 3 8 21M16 3l-2 18"/>',
        'ban'       => '<circle cx="12" cy="12" r="9"/><path d="m5.6 5.6 12.8 12.8"/>',
        'shield'    => '<path d="M12 3 4 6v6c0 5 3.5 8 8 9 4.5-1 8-4 8-9V6z"/>',
        'key'       => '<circle cx="8" cy="15" r="4"/><path d="m11 12 9-9M16 7l3 3"/>',
        'file'      => '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5M9 13h6M9 17h6"/>',
        'settings'  => '<path d="M4 6h10M18 6h2M4 12h4M12 12h8M4 18h12M20 18h0"/><circle cx="16" cy="6" r="2"/><circle cx="10" cy="12" r="2"/><circle cx="18" cy="18" r="2"/>',
        'logout'    => '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9"/>',
        'play'      => '<path d="M7 4v16l13-8z"/>',
        'stop'      => '<rect x="6" y="6" width="12" height="12" rx="2"/>',
        'trash'     => '<path d="M3 6h18M8 6V4h8v2M6 6l1 14h10l1-14M10 11v5M14 11v5"/>',
        'plus'      => '<path d="M12 5v14M5 12h14"/>',
        'x'         => '<path d="M18 6 6 18M6 6l12 12"/>',
        'edit'      => '<path d="M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z"/>',
        'bell'      => '<path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9M10.3 21a1.9 1.9 0 0 0 3.4 0"/>',
        'message'   => '<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>',
        'move'      => '<path d="M5 12h14M13 6l6 6-6 6"/>',
        'refresh'   => '<path d="M21 12a9 9 0 1 1-3-6.7L21 8M21 3v5h-5"/>',
        'search'    => '<circle cx="11" cy="11" r="7"/><path d="m21 21-4.3-4.3"/>',
        'globe'     => '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>',
        'copy'      => '<rect x="9" y="9" width="11" height="11" rx="2"/><path d="M5 15V5a2 2 0 0 1 2-2h10"/>',
        'menu'      => '<path d="M4 6h16M4 12h16M4 18h16"/>',
        'mic-off'   => '<path d="m3 3 18 18M9 9v2a3 3 0 0 0 5 2.2M15 9.3V6a3 3 0 0 0-5.9-.8M5 11a7 7 0 0 0 11 5.7M19 11a7 7 0 0 1-.6 2.8M12 18v3"/>',
        'volume-off'=> '<path d="M11 5 6 9H2v6h4l5 4zM22 9l-6 6M16 9l6 6"/>',
        'moon'      => '<path d="M20 14.5A8 8 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5z"/>',
        'lock'      => '<rect x="4" y="11" width="16" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/>',
        'up'        => '<path d="M12 19V5M5 12l7-7 7 7"/>',
        'down'      => '<path d="M12 5v14M19 12l-7 7-7-7"/>',
        'grip'      => '<circle cx="9" cy="6" r="1.5" fill="currentColor"/><circle cx="15" cy="6" r="1.5" fill="currentColor"/><circle cx="9" cy="12" r="1.5" fill="currentColor"/><circle cx="15" cy="12" r="1.5" fill="currentColor"/><circle cx="9" cy="18" r="1.5" fill="currentColor"/><circle cx="15" cy="18" r="1.5" fill="currentColor"/>',
        'kick'      => '<path d="M15 3h4a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-4M10 17l-5-5 5-5M5 12h12"/>',
    ];
    $inner = $paths[$name] ?? '';
    return sprintf(
        '<svg class="i" width="%1$d" height="%1$d" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">%2$s</svg>',
        $size,
        $inner,
    );
}

/** Dołącza fragment szablonu (bez layoutu). */
function partial(string $template, array $vars = []): void
{
    View::render($template, $vars, '');
}

/** Adres zasobu z numerem wersji (data zmiany pliku) – po aktualizacji przeglądarka pobierze nowy plik. */
function asset(string $path): string
{
    $path = ltrim($path, '/');
    $file = App::path('assets/' . $path);
    return 'assets/' . $path . '?v=' . (is_file($file) ? (string) filemtime($file) : App::VERSION);
}

/** Plakietka rangi (kolor nakłada app.js z atrybutu data-color, bo CSP nie pozwala na style inline). */
function rank_badge(int $id, array $ranks): string
{
    $r = $ranks[$id] ?? ['name' => 'User', 'color' => '#8d95a8'];
    return '<span class="badge rank" data-color="' . e($r['color']) . '">' . e($r['name']) . '</span>';
}

/** Kolorowa kropka kanału. */
function swatch(string $color): string
{
    return '<span class="swatch" data-color="' . e(Format::color($color, '#3b82f6')) . '"></span>';
}
