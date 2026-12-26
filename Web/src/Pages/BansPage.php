<?php
/**
 * Zbanowani klienci: odbanowanie i usuwanie z rejestru.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\{Input, Ranks};

final class BansPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        $api = $this->api();
        $cid = Input::int('cid');
        if ($cid < 1) {
            $this->done(t('flash.unknown_action'), 'error');
        }
        match ($action) {
            'unban'  => $this->act(fn () => $api->post("clients/{$cid}/unban"), t('flash.unbanned')),
            'forget' => $this->act(fn () => $api->post("clients/{$cid}/forget"), t('flash.forgotten')),
            default  => parent::post($action),
        };
    }

    #[\Override]
    protected function show(): void
    {
        $api = $this->api();
        $banned = array_values(array_filter($api->get('clients'), static fn (array $c): bool => (bool) ($c['banned'] ?? false)));
        $this->render('bans', [
            'banned' => $banned,
            'ranks'  => Ranks::map($api->get('ranks')['custom'] ?? []),
        ], t('nav.bans'));
    }
}
