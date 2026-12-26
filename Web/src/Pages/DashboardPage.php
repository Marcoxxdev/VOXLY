<?php
/**
 * Przegląd: statystyki serwera i drzewo kanałów z osobami (odświeżane na żywo).
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\App;
use Voxly\Web\Support\{ChannelTree, Input, Ranks, View};

final class DashboardPage extends Page
{
    #[\Override]
    protected function show(): void
    {
        $api = $this->api();
        $channels = $api->get('channels');
        $users = $api->get('users');
        $rows = ChannelTree::build($channels, $users);

        if (Input::str('partial') === 'tree') {
            View::render('tree', ['rows' => $rows, 'ranks' => Ranks::map($api->get('ranks')['custom'] ?? [])], '');
            return;
        }

        $ranksInfo = $api->get('ranks');
        $this->render('dashboard', [
            'status'  => $api->get('status'),
            'rows'    => $rows,
            'ranks'   => Ranks::map($ranksInfo['custom'] ?? []),
            'refresh' => (int) App::config('refresh_seconds', 10),
        ], t('nav.dashboard'));
    }
}
