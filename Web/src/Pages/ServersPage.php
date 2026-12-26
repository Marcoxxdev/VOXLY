<?php
/**
 * Serwery Voxly: dodawanie po adresie i porcie panelu, edycja, test połączenia, usuwanie i wybór aktywnego.
 */
declare(strict_types=1);

namespace Voxly\Web\Pages;

use Voxly\Web\Api\ApiException;
use Voxly\Web\Support\{Auth, Input, ServerStore};

final class ServersPage extends Page
{
    #[\Override]
    protected function post(string $action): void
    {
        $id = Input::str('id');
        match ($action) {
            'add'    => $this->add(),
            'edit'   => $this->edit($id),
            'test'   => $this->test($id),
            'switch' => $this->choose(Input::str('server') !== '' ? Input::str('server') : $id),
            'delete' => $this->delete($id),
            default  => parent::post($action),
        };
    }

    /** @return array{0:string,1:string,2:int,3:string} alias, host, port, scheme z formularza (po walidacji) */
    private function form(): array
    {
        $host = strtolower(Input::str('host'));
        $port = Input::int('port', 8080);
        $scheme = Input::str('scheme') === 'https' ? 'https' : 'http';
        $alias = Input::str('alias');
        if ($alias === '') {
            $alias = $host . ':' . $port;
        }
        $error = ServerStore::validate($alias, $host, $port, $scheme);
        if ($error !== null) {
            $this->done(t($error), 'error');
        }
        return [$alias, $host, $port, $scheme];
    }

    /** Łączy się z panelem serwera podanym hasłem. Przy błędzie wraca na stronę z opisem. @return array<string,mixed> */
    private function check(string $scheme, string $host, int $port, string $password): array
    {
        try {
            return Auth::probe($scheme, $host, $port, $password);
        } catch (ApiException $e) {
            $this->done(self::errorTextFor($e, $scheme . '://' . $host . ':' . $port), 'error');
        }
    }

    private function add(): never
    {
        [$alias, $host, $port, $scheme] = $this->form();
        $password = Input::text('password');
        if ($password === '') {
            $this->done(t('srv.err_password'), 'error');
        }
        if (count(ServerStore::all()) >= ServerStore::MAX_SERVERS) {
            $this->done(t('srv.err_limit'), 'error');
        }
        $status = $this->check($scheme, $host, $port, $password);
        $id = ServerStore::add($alias, $host, $port, $scheme, $password);
        Auth::select($id);
        $this->done(t('srv.added', $alias, (string) ($status['version'] ?? '?')), 'ok', url('dashboard'));
    }

    private function edit(string $id): never
    {
        $current = ServerStore::get($id) ?? $this->done(t('err.NotFound'), 'error');
        [$alias, $host, $port, $scheme] = $this->form();
        $password = Input::text('password');
        $effective = $password !== '' ? $password : (ServerStore::password($current) ?? '');
        $this->check($scheme, $host, $port, $effective);
        ServerStore::update($id, ['alias' => $alias, 'host' => $host, 'port' => $port, 'scheme' => $scheme, 'password' => $password]);
        unset($_SESSION['tokens'][$id]);   // nowy adres lub hasło: logujemy się od nowa
        $this->done(t('flash.saved'));
    }

    private function test(string $id): never
    {
        $server = ServerStore::get($id) ?? $this->done(t('err.NotFound'), 'error');
        $status = $this->check((string) $server['scheme'], (string) $server['host'], (int) $server['port'], ServerStore::password($server) ?? '');
        $this->done(t('srv.test_ok', $server['alias'], (string) ($status['version'] ?? '?'), (int) ($status['online'] ?? 0), (int) ($status['max'] ?? 0)));
    }

    private function choose(string $id): never
    {
        if (!Auth::select($id)) {
            $this->done(t('err.NotFound'), 'error');
        }
        $this->done(t('srv.switched', Auth::alias()), 'ok', url('dashboard'));
    }

    private function delete(string $id): never
    {
        if (!ServerStore::remove($id)) {
            $this->done(t('err.NotFound'), 'error');
        }
        unset($_SESSION['tokens'][$id]);
        $this->done(t('flash.deleted'));
    }

    #[\Override]
    protected function show(): void
    {
        $this->render('servers', [
            'servers'  => Auth::servers(),
            'activeId' => (string) (Auth::active()['id'] ?? ''),
        ], t('nav.servers'));
    }
}
