<?php
/**
 * Kanały: tworzenie, edycja (nazwa, kolor, hasło, dostęp rang), usuwanie i kolejność.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\{Input, Ranks};

final class ChannelsPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        $api = $this->api();
        $id = Input::int('id');
        $access = array_reduce(Input::ints('access'), static fn (int $mask, int $bit): int => $mask | ($bit & 255), 0);
        match ($action) {
            'create' => $this->act(fn () => $api->post('channels', [
                'name'     => Input::str('name'),
                'color'    => Input::str('color'),
                'password' => Input::text('password'),
                'access'   => $access,
            ]), t('flash.channel_created')),
            'edit'   => $this->act(fn () => $api->put("channels/{$id}", [
                'name'         => Input::str('name'),
                'color'        => Input::str('color'),
                'passwordMode' => in_array(Input::str('pwmode'), ['set', 'remove'], true) ? Input::str('pwmode') : 'keep',
                'password'     => Input::text('password'),
                'access'       => $access,
            ]), t('flash.saved')),
            'delete' => $this->act(fn () => $api->delete("channels/{$id}"), t('flash.deleted')),
            'move'   => $this->act(fn () => $api->post("channels/{$id}/move", ['index' => Input::int('index')]), t('flash.moved_channel')),
            default  => parent::post($action),
        };
    }

    #[\Override]
    protected function show(): void
    {
        $api = $this->api();
        $ranksInfo = $api->get('ranks');
        $this->render('channels', [
            'channels' => $api->get('channels'),
            'ranks'    => Ranks::map($ranksInfo['custom'] ?? []),
        ], t('nav.channels'));
    }
}
