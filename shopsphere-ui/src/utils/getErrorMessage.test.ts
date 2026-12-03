import { describe, expect, it } from 'vitest';
import { AxiosError, AxiosHeaders } from 'axios';
import type { AxiosResponse } from 'axios';
import { getErrorMessage } from './getErrorMessage';

// Makes an error like the one axios gives when the API answers with an error status.
function apiError(status: number, data: unknown): AxiosError {
  const response = {
    status,
    statusText: '',
    data,
    headers: {},
    config: { headers: new AxiosHeaders() },
  } as AxiosResponse;

  return new AxiosError('Request failed', 'ERR_BAD_REQUEST', undefined, undefined, response);
}

describe('getErrorMessage', () => {
  it('reads a list of errors from our controllers', () => {
    const error = apiError(400, { message: 'Registration failed.', errors: ['Email is taken.', 'Password too short.'] });
    expect(getErrorMessage(error)).toBe('Email is taken. Password too short.');
  });

  it('reads field errors from automatic validation', () => {
    const error = apiError(400, { title: 'One or more validation errors occurred.', errors: { Quantity: ['Quantity must be between 1 and 10.'] } });
    expect(getErrorMessage(error)).toBe('Quantity must be between 1 and 10.');
  });

  it('reads a single message', () => {
    expect(getErrorMessage(apiError(401, { message: 'Invalid email or password.' }))).toBe('Invalid email or password.');
  });

  it('gives a clear text for 403 without a body', () => {
    expect(getErrorMessage(apiError(403, ''))).toBe('You do not have permission to do this.');
  });

  it('tells the user when the server cannot be reached', () => {
    const networkError = new AxiosError('Network Error', 'ERR_NETWORK');
    expect(getErrorMessage(networkError)).toBe('Could not reach the server. Is the API running?');
  });

  it('handles errors that are not from axios', () => {
    expect(getErrorMessage(new Error('boom'))).toBe('Something went wrong.');
  });
});
