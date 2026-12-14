<?php
/**
 * Bazowa klasa strony: klient API, flash, render, obsługa błędów.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Api\{ApiException, Client};
use Voxly\Web\Support\{Auth, Flash, I18n, Input, ServerStore, View};

abstract class Page
{
    public function __construct(protected readonly string $route)
    {
    }

    abstract protected function show(): void;

    /** Obsługa akcji POST. Domyślnie: nieznana akcja. */
    protected function post(string $action): void
    {
        $this->done(t('flash.unknown_action'), 'error');
    }

    final public function run(): void
    {
        try {
            if (Input::isPost()) {
                $this->post(Input::str('action'));
            }
            $this->show();
        } catch (ApiException $e) {
            $this->handleError($e);
        }
    }

    protected function api(): Client
    {
        return Auth::api();
    }

    protected function render(string $template, array $data = [], string $title = '', string $layout = 'layout'): void
    {
        $servers = [];
        foreach (Auth::servers() as $id => $s) {
            $servers[$id] = (string) $s['alias'];
        }
        View::render($template, $data + [
            'route'      => $this->route,
            'title'      => $title,
            'alias'      => Auth::alias(),
            'switchServers' => $servers,   // lista do przełącznika w nagłówku (nazwa inna niż 'servers' w widoku Serwery)
            'activeId'   => (string) (Auth::active()['id'] ?? ''),
            'flash'      => Flash::pull(),
            'lang'       => I18n::lang(),
        ], $layout);
    }

    /** Flash + przekierowanie (wzorzec Post/Redirect/Get). */
    protected function done(string $message, string $type = 'ok', ?string $to = null): never
    {
        Flash::add($type, $message);
        $qs = preg_replace('/[\x00-\x1F\x7F]/', '', (string) ($_SERVER['QUERY_STRING'] ?? ''));
        redirect($to ?? 'index.php' . ($qs !== '' ? '?' . $qs : ''));
    }

    /** Wykonuje akcję API i wraca na stronę z komunikatem (sukces albo opis błędu). */
    protected function act(callable $call, string $okMessage): never
    {
        try {
            $call();
        } catch (ApiException $e) {
            $this->done($this->errorText($e), 'error');
        }
        $this->done($okMessage);
    }

    /** Opis błędu API po polsku/angielsku; $url = adres serwera, którego dotyczy błąd (domyślnie aktywny). */
    public static function errorTextFor(ApiException $e, ?string $url = null): string
    {
        $key = 'err.' . $e->errorCode();
        if (I18n::has($key)) {
            $url ??= Auth::url();
            return t($key, $url !== '' ? $url : '?', $e->status() > 0 ? (string) $e->status() : '?', $e->retryAfter());
        }
        return t('err.Error') . ' (' . $e->errorCode() . ')';
    }

    protected function errorText(ApiException $e): string
    {
        return self::errorTextFor($e);
    }

    private function handleError(ApiException $e): void
    {
        if ($e->errorCode() === 'NoServer') {
            Flash::add('error', t('srv.none_hint'));
            redirect(url('servers'));
        }
        $text = $this->errorText($e);
        if (Input::isPost()) {
            $this->done($text, 'error');
        }
        View::render('error', [
            'title'      => t('error.title'),
            'message'    => $text,
            'connection' => $e->isConnection() || $e->errorCode() === 'BadPassword',   // błąd dotyczy połączenia z serwerem: podpowiedź "sprawdź w Serwery"
        ], 'auth');
    }
}
