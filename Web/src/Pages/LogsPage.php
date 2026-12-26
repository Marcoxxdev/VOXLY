<?php
/**
 * Dziennik zdarzeń serwera (wejścia i wyjścia), najnowsze na górze.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\Input;

final class LogsPage extends Page
{
    private const array LIMITS = [50, 100, 250, 500, 1000, 2000];

    #[\Override]
    protected function show(): void
    {
        $limit = Input::int('limit', 100);
        if (!in_array($limit, self::LIMITS, true)) {
            $limit = 100;
        }
        $this->render('logs', [
            'entries' => $this->api()->get('log', ['limit' => $limit]),
            'limit'   => $limit,
            'limits'  => self::LIMITS,
        ], t('nav.logs'));
    }
}
