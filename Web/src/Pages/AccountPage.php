<?php
/**
 * Konto panelu: zmiana hasła do tego panelu.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Support\{Account, Input};

final class AccountPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        if ($action !== 'password') {
            parent::post($action);
        }
        $old = Input::text('old'); $new = Input::text('new'); $again = Input::text('again');
        if (!Account::verify($old)) {
            $this->done(t('acc.bad_old'), 'error');
        }
        if (strlen($new) < Account::MIN_PASSWORD) {
            $this->done(t('acc.too_short', Account::MIN_PASSWORD), 'error');
        }
        if ($new !== $again) {
            $this->done(t('acc.mismatch'), 'error');
        }
        Account::setPassword($new);
        $this->done(t('acc.changed'));
    }

    #[\Override]
    protected function show(): void
    {
        $this->render('account', ['min' => Account::MIN_PASSWORD], t('nav.account'));
    }
}
