<?php
/**
 * Własne rangi z uprawnieniami (User, Channel Admin i Admin są wbudowane i stałe).
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\Input;

final class RanksPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        $api = $this->api();
        $id = Input::int('id', 255);
        match ($action) {
            'save'   => $this->act(fn () => $api->post('ranks', [
                'id'    => $id,
                'name'  => Input::str('name'),
                'color' => Input::str('color'),
                'perms' => array_reduce(Input::ints('perm'), static fn (int $mask, int $bit): int => $mask | ($bit & 511), 0),
            ]), t('flash.saved')),
            'delete' => $this->act(fn () => $api->delete("ranks/{$id}"), t('flash.deleted')),
            default  => parent::post($action),
        };
    }

    #[\Override]
    protected function show(): void
    {
        $info = $this->api()->get('ranks');
        $this->render('ranks', [
            'custom'    => $info['custom'] ?? [],
            'perms'     => $info['perms'] ?? [],
            'maxCustom' => (int) ($info['maxCustom'] ?? 5),
            'maxName'   => (int) ($info['maxName'] ?? 24),
        ], t('nav.ranks'));
    }
}
