<?php
/**
 * Prosty silnik widoków (czyste PHP; wszystko escapowane przez e()).
 * Na bazie Maras TS3 Panel (MIT, © 2026 Maras).
 */
declare(strict_types=1);

namespace Voxly\Web\Support;

use Voxly\Web\App;

final class View
{
    public static function render(string $template, array $vars = [], string $layout = 'layout'): void
    {
        $content = self::capture($template, $vars);
        echo $layout === '' ? $content : self::capture($layout, $vars + ['content' => $content]);
    }

    private static function capture(string $template, array $vars): string
    {
        $file = App::path("templates/{$template}.php");
        return (static function () use ($file, $vars): string {
            extract($vars, EXTR_SKIP);
            ob_start();
            include $file;
            return (string) ob_get_clean();
        })();
    }
}
