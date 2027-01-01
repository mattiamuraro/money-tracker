import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { getApiErrorMessage, isUnauthorizedError } from './api-error';

const httpError = (status: number, error: unknown) =>
  new HttpErrorResponse({ status, error, url: '/api/v1/categories/1' });

describe('getApiErrorMessage', () => {
  it('prefers the ProblemDetails detail over the generic HTTP message', () => {
    const error = httpError(409, {
      title: 'Conflict',
      detail: 'Cannot delete a category that has associated payments.',
    });
    expect(getApiErrorMessage(error, 'fallback')).toBe(
      'Cannot delete a category that has associated payments.',
    );
  });

  it('returns the first validation message of a ValidationProblemDetails', () => {
    const error = httpError(400, {
      title: 'Validation error',
      errors: { Amount: ['Amount must be greater than 0.'] },
    });
    expect(getApiErrorMessage(error, 'fallback')).toBe('Amount must be greater than 0.');
  });

  it('parses ProblemDetails sent as a JSON string', () => {
    const error = httpError(404, JSON.stringify({ detail: 'Payment not found.' }));
    expect(getApiErrorMessage(error, 'fallback')).toBe('Payment not found.');
  });

  it('explains network failures', () => {
    expect(getApiErrorMessage(httpError(0, null), 'fallback')).toContain('Cannot reach the server');
  });

  it('falls back when a server error carries no useful detail', () => {
    expect(
      getApiErrorMessage(httpError(500, { title: 'Internal Server Error' }), 'Unable to save.'),
    ).toBe('Unable to save.');
  });

  it('uses Error.message for non-HTTP errors', () => {
    expect(getApiErrorMessage(new Error('boom'), 'fallback')).toBe('boom');
    expect(getApiErrorMessage('weird', 'fallback')).toBe('fallback');
  });

  it('detects unauthorized responses', () => {
    expect(isUnauthorizedError(httpError(401, null))).toBe(true);
    expect(isUnauthorizedError(httpError(403, null))).toBe(false);
  });
});
