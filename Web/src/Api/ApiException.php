<?php
/**
 * Błąd zwrócony przez panel Voxly (kod z pola "error") albo problem z połączeniem.
 */
declare(strict_types=1);

namespace Voxly\Web\Api;

final class ApiException extends \RuntimeException
{
    public function __construct(
        private readonly string $errorCode,
        private readonly int $httpStatus = 0,
        private readonly int $retry = 0,
        string $detail = '',
    ) {
        parent::__construct($detail !== '' ? $detail : $errorCode);
    }

    public function errorCode(): string
    {
        return $this->errorCode;
    }

    public function status(): int
    {
        return $this->httpStatus;
    }

    /** Za ile sekund można ponowić logowanie (kod Locked). */
    public function retryAfter(): int
    {
        return $this->retry;
    }

    /** Brak połączenia z panelem serwera albo pod adresem odpowiada coś innego. */
    public function isConnection(): bool
    {
        return in_array($this->errorCode, ['Unreachable', 'NotPanel'], true);
    }

    public function isUnauthorized(): bool
    {
        return $this->errorCode === 'Unauthorized';
    }
}
