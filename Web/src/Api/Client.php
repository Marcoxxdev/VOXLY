<?php
/**
 * Klient API panelu serwera Voxly (HTTP + JSON, token Bearer).
 * Połączenie idzie z serwera WWW do panelu (zwykle http://127.0.0.1:PORT), przeglądarka rozmawia tylko z tą aplikacją.
 */
declare(strict_types=1);

namespace Voxly\Web\Api;

final class Client
{
    private ?string $token = null;
    /** @var (callable(): string)|null Zwraca nowy token, gdy stary wygasł. */
    private $relogin = null;

    public function __construct(
        private readonly string $baseUrl,
        private readonly float $timeout = 5.0,
        private readonly string $clientIp = '',
    ) {
    }

    public function setToken(?string $token): void
    {
        $this->token = $token;
    }

    public function token(): ?string
    {
        return $this->token;
    }

    /** @param callable(): string $callback */
    public function onExpired(callable $callback): void
    {
        $this->relogin = $callback;
    }

    public function login(string $password): string
    {
        $data = $this->send('POST', 'login', ['password' => $password], false);
        $token = is_array($data) ? ($data['token'] ?? '') : '';
        if (!is_string($token) || $token === '') {
            throw new ApiException('NotPanel', 200);
        }
        return $this->token = $token;
    }

    public function logout(): void
    {
        try {
            $this->send('POST', 'logout', [], true);
        } catch (ApiException) {
            // sesja i tak wygaśnie po stronie serwera
        }
        $this->token = null;
    }

    /** @param array<string, scalar> $query */
    public function get(string $path, array $query = []): mixed
    {
        return $this->call('GET', $path, null, $query);
    }

    /** @param array<string, mixed> $body */
    public function post(string $path, array $body = []): mixed
    {
        return $this->call('POST', $path, $body);
    }

    /** @param array<string, mixed> $body */
    public function put(string $path, array $body = []): mixed
    {
        return $this->call('PUT', $path, $body);
    }

    public function delete(string $path): mixed
    {
        return $this->call('DELETE', $path, null);
    }

    /** @param array<string, mixed>|null $body @param array<string, scalar> $query */
    private function call(string $method, string $path, ?array $body, array $query = []): mixed
    {
        try {
            return $this->send($method, $path, $body, true, $query);
        } catch (ApiException $e) {
            if (!$e->isUnauthorized() || $this->relogin === null) {
                throw $e;
            }
            $this->token = ($this->relogin)();   // sesja panelu Voxly wygasła: logujemy się po cichu raz jeszcze
            return $this->send($method, $path, $body, true, $query);
        }
    }

    /** @param array<string, mixed>|null $body @param array<string, scalar> $query */
    private function send(string $method, string $path, ?array $body, bool $auth, array $query = []): mixed
    {
        $url = rtrim($this->baseUrl, '/') . '/api/' . ltrim($path, '/') . ($query !== [] ? '?' . http_build_query($query) : '');
        $headers = ['Accept: application/json'];
        if ($auth && $this->token !== null) {
            $headers[] = 'Authorization: Bearer ' . $this->token;
        }
        if ($this->clientIp !== '') {
            $headers[] = 'X-Forwarded-For: ' . $this->clientIp;   // panel Voxly liczy blokadę logowania per prawdziwy adres osoby
        }
        $payload = null;
        if ($method === 'POST' || $method === 'PUT') {
            // zawsze wysyłamy treść (min. "{}"), bo serwer odrzuca POST/PUT bez Content-Length
            $payload = json_encode($body === null || $body === [] ? new \stdClass() : $body, JSON_UNESCAPED_UNICODE | JSON_THROW_ON_ERROR);
            $headers[] = 'Content-Type: application/json';
        }

        [$status, $raw] = function_exists('curl_init')
            ? $this->viaCurl($method, $url, $headers, $payload)
            : $this->viaStream($method, $url, $headers, $payload);

        $data = $raw === '' ? [] : json_decode($raw, true);
        if ($status >= 200 && $status < 300) {
            return is_array($data) ? $data : throw new ApiException('NotPanel', $status);
        }
        if (!is_array($data) || !isset($data['error']) || !is_string($data['error'])) {
            throw new ApiException('NotPanel', $status, 0, 'HTTP ' . $status);
        }
        throw new ApiException($data['error'], $status, (int) ($data['retryAfter'] ?? 0));
    }

    /** @param list<string> $headers @return array{0:int,1:string} */
    private function viaCurl(string $method, string $url, array $headers, ?string $payload): array
    {
        $ch = curl_init($url);
        curl_setopt_array($ch, [
            CURLOPT_CUSTOMREQUEST  => $method,
            CURLOPT_RETURNTRANSFER => true,
            CURLOPT_HTTPHEADER     => $headers,
            CURLOPT_CONNECTTIMEOUT_MS => (int) ($this->timeout * 1000),
            CURLOPT_TIMEOUT        => 15,
            CURLOPT_FOLLOWLOCATION => false,
            CURLOPT_PROTOCOLS      => CURLPROTO_HTTP | CURLPROTO_HTTPS,
        ]);
        if ($payload !== null) {
            curl_setopt($ch, CURLOPT_POSTFIELDS, $payload);
        }
        $raw = curl_exec($ch);
        if ($raw === false) {
            $detail = curl_error($ch);
            curl_close($ch);
            throw new ApiException('Unreachable', 0, 0, $detail);
        }
        $status = (int) curl_getinfo($ch, CURLINFO_RESPONSE_CODE);
        curl_close($ch);
        return [$status, (string) $raw];
    }

    /** @param list<string> $headers @return array{0:int,1:string} */
    private function viaStream(string $method, string $url, array $headers, ?string $payload): array
    {
        $context = stream_context_create(['http' => [
            'method'          => $method,
            'header'          => implode("\r\n", $headers),
            'content'         => $payload ?? '',
            'timeout'         => 15,
            'ignore_errors'   => true,
            'follow_location' => 0,
        ]]);
        $raw = @file_get_contents($url, false, $context);
        if ($raw === false || !isset($http_response_header[0])) {
            throw new ApiException('Unreachable');
        }
        preg_match('#\s(\d{3})\b#', $http_response_header[0], $m);
        return [(int) ($m[1] ?? 0), $raw];
    }
}
