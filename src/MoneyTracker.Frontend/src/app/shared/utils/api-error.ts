import { HttpErrorResponse } from '@angular/common/http';

interface ProblemDetailsLike {
  title?: string;
  detail?: string;
  errors?: Record<string, string[] | string> | string[];
}

let unreachableMessage = 'Cannot reach the server. Check your connection and try again.';

/** Lets the i18n layer localize the "server unreachable" message. */
export function setUnreachableServerMessage(message: string): void {
  unreachableMessage = message;
}

/**
 * Extracts a human readable message from an API failure.
 * Prefers RFC 7807 ProblemDetails (`detail`, validation `errors`, `title`) over the
 * generic HttpErrorResponse message, which only contains the URL and status text.
 */
export function getApiErrorMessage(error: unknown, fallbackMessage: string): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) {
      return unreachableMessage;
    }

    const body = parseBody(error.error);
    const validationMessage = body ? firstValidationMessage(body.errors) : null;

    if (validationMessage) return validationMessage;
    if (body?.detail) return body.detail;
    if (body?.title && error.status !== 500) return body.title;
    if (typeof error.error === 'string' && error.error.trim() && error.error.length < 300) {
      return error.error.trim();
    }

    return fallbackMessage;
  }

  if (error instanceof Error && error.message) return error.message;
  return fallbackMessage;
}

/** True when the failure is an expired/invalid session (handled by the auth interceptor). */
export function isUnauthorizedError(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 401;
}

function parseBody(raw: unknown): ProblemDetailsLike | null {
  if (!raw) return null;
  if (typeof raw === 'object') return raw as ProblemDetailsLike;
  if (typeof raw === 'string') {
    try {
      const parsed = JSON.parse(raw);
      return typeof parsed === 'object' && parsed ? (parsed as ProblemDetailsLike) : null;
    } catch {
      return null;
    }
  }
  return null;
}

function firstValidationMessage(errors: ProblemDetailsLike['errors']): string | null {
  if (!errors) return null;
  const values = Array.isArray(errors) ? errors : Object.values(errors);
  for (const value of values) {
    const message = Array.isArray(value) ? value[0] : value;
    if (typeof message === 'string' && message.trim()) return message.trim();
  }
  return null;
}
