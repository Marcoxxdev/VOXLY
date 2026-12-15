<?php
/**
 * Ustawienia serwera: nazwa listy kanałów, limit osób, limit znaków opisu kanału, hasło wejścia na serwer.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\Input;

final class SettingsPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        if ($action !== 'save') {
            parent::post($action);
        }
        $api = $this->api();
        $body = [
            'title'                 => Input::str('title'),
            'maxUsers'              => Input::int('maxUsers'),
            'serverPasswordEnabled' => Input::bool('pw_enabled'),
        ];
        // pusty wpis = bez zmiany (Input::int zwróciłby 0, które serwer odrzuci jako zbyt mały limit)
        if (Input::str('maxChannelDesc') !== '') {
            $body['maxChannelDesc'] = Input::int('maxChannelDesc');
        }
        if (Input::text('pw') !== '') {
            $body['serverPassword'] = Input::text('pw');
        }
        $this->act(fn () => $api->put('settings', $body), t('flash.saved'));
    }

    #[\Override]
    protected function show(): void
    {
        $this->render('settings', ['s' => $this->api()->get('settings')], t('nav.settings'));
    }
}
