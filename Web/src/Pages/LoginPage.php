<?php
/**
 * Logowanie / wylogowanie.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Api\ApiException;
use Voxly\Web\App;
use Voxly\Web\Support\{Auth, Flash, I18n, Input, RateLimiter, View};

final class LoginPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        if ($action === 'logout') {
            Auth::logout();
            $this->done(t('login.logged_out'), 'ok', url('login'));
        }
        if ($action !== 'login') {
            parent::post($action);
        }
        if (RateLimiter::blocked()) {
            $this->done(t('login.blocked'), 'error', url('login'));
        }
        $password = Input::text('password');
        if ($password === '') {
            $this->done(t('login.fill'), 'error', url('login'));
        }
        try {
            Auth::attempt(Input::int('server'), $password);
        } catch (ApiException $e) {
            if (!$e->isConnection() && $e->errorCode() === 'BadPassword') {
                RateLimiter::fail();
            }
            $this->done($this->errorText($e), 'error', url('login'));
        }
        RateLimiter::clear();
        $this->done(t('login.welcome'), 'ok', url('dashboard'));
    }

    #[\Override]
    protected function show(): void
    {
        View::render('login', [
            'title'   => t('login.title'),
            'servers' => App::config('servers', []),
            'flash'   => Flash::pull(),
            'lang'    => I18n::lang(),
        ], 'auth');
    }
}
