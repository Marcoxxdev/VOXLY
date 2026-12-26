<?php
/**
 * Klienci: osoby online (przenoszenie, rozłączanie, ban, ranga) oraz cały rejestr klientów.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\{Input, Ranks};

final class ClientsPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        $api = $this->api();
        $uid = Input::int('uid', -1);   // numer osoby online (połączenia)
        $cid = Input::int('cid');      // numer klienta w rejestrze
        if (in_array($action, ['move', 'lobby', 'kick'], true) && $uid < 0) {
            $this->done(t('flash.unknown_action'), 'error');
        }
        if (in_array($action, ['ban', 'unban', 'forget', 'disconnect', 'rank'], true) && $cid < 1) {
            $this->done(t('flash.unknown_action'), 'error');
        }
        match ($action) {
            'move'       => $this->act(fn () => $api->post("users/{$uid}/move", ['channelId' => Input::int('channel', -1)]), t('flash.moved')),
            'lobby'      => $this->act(fn () => $api->post("users/{$uid}/lobby"), t('flash.moved_lobby')),
            'kick'       => $this->act(fn () => $api->post("users/{$uid}/disconnect"), t('flash.disconnected')),
            'ban'        => $this->act(fn () => $api->post("clients/{$cid}/ban"), t('flash.banned')),
            'unban'      => $this->act(fn () => $api->post("clients/{$cid}/unban"), t('flash.unbanned')),
            'forget'     => $this->act(fn () => $api->post("clients/{$cid}/forget"), t('flash.forgotten')),
            'disconnect' => $this->act(fn () => $api->post("clients/{$cid}/disconnect"), t('flash.disconnected')),
            'rank'       => $this->act(fn () => $api->post("clients/{$cid}/rank", [
                'rank'      => Input::int('rank', -1),
                'channelId' => Input::int('admin_channel', -1),
            ]), t('flash.rank_set')),
            default      => parent::post($action),
        };
    }

    #[\Override]
    protected function show(): void
    {
        $api = $this->api();
        $view = Input::str('view') === 'all' ? 'all' : 'online';
        $channels = $api->get('channels');
        $ranksInfo = $api->get('ranks');
        $data = [
            'view'     => $view,
            'channels' => $channels,
            'chNames'  => array_column($channels, 'name', 'id'),
            'ranks'    => Ranks::map($ranksInfo['custom'] ?? []),
        ];
        if ($view === 'online') {
            $data['users'] = $api->get('users');
        } else {
            $data['clients'] = $api->get('clients');
        }
        $this->render('clients', $data, t('nav.clients'));
    }
}
