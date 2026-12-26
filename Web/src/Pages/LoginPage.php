<?php
/**
 * Logowanie do panelu, pierwsze uruchomienie (ustawienie hasła) i wylogowanie.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\{Account, Auth, Flash, I18n, Input, RateLimiter, View};

final class LoginPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        if ($action === 'logout') {
            Auth::logout();
            $this->done(t('login.logged_out'), 'ok', url('login'));
        }
        if ($action === 'setup') {
            $this->setup();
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
        if (!Account::verify($password)) {
            RateLimiter::fail();
            $this->done(t('login.bad_password'), 'error', url('login'));
        }
        RateLimiter::clear();
        Auth::enter();
        $this->done(t('login.welcome'), 'ok', url(Auth::active() === null ? 'servers' : 'dashboard'));
    }

    /** Pierwsze uruchomienie: kod z pliku storage/setup.code + nowe hasło panelu. */
    private function setup(): never
    {
        if (Account::isSetUp()) {
            $this->done(t('flash.unknown_action'), 'error', url('login'));
        }
        if (RateLimiter::blocked()) {
            $this->done(t('login.blocked'), 'error', url('login'));
        }
        $password = Input::text('password');
        if (strlen($password) < Account::MIN_PASSWORD) {
            $this->done(t('acc.too_short', Account::MIN_PASSWORD), 'error', url('login'));
        }
        if ($password !== Input::text('again')) {
            $this->done(t('acc.mismatch'), 'error', url('login'));
        }
        if (!Account::setUp(Input::text('code'), $password)) {
            RateLimiter::fail();
            $this->done(t('login.bad_code'), 'error', url('login'));
        }
        RateLimiter::clear();
        Auth::enter();
        $this->done(t('login.setup_done'), 'ok', url('servers'));
    }

    #[\Override]
    protected function show(): void
    {
        $setup = !Account::isSetUp();
        if ($setup) {
            Account::ensureSetupCode();
        }
        View::render('login', [
            'title'   => $setup ? t('login.setup_title') : t('login.title'),
            'setup'   => $setup,
            'flash'   => Flash::pull(),
            'lang'    => I18n::lang(),
        ], 'auth');
    }
}
