import { HttpErrorResponse } from '@angular/common/http';

import { AppErrorKind, toAppError } from './app-error';

function response(status: number, body: unknown = null): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: body });
}

describe('toAppError', () => {
  it.each<[number, AppErrorKind]>([
    [0, 'network'],
    [400, 'validation'],
    [401, 'unauthorized'],
    [403, 'forbidden'],
    [404, 'notFound'],
    [409, 'unknown'],
    [500, 'server'],
    [503, 'server'],
  ])('toAppError_status%i_isKind%s', (status, kind) => {
    const error = toAppError(response(status, { title: 'RAW', detail: 'RAW SERVER TEXT' }));

    expect(error.kind).toBe(kind);
    expect(error.status).toBe(status);
    expect(error.message).not.toContain('RAW');
  });

  it('toAppError_validationProblem_keepsFieldErrors', () => {
    const errors = { author: ['a'], text: ['b'] };

    expect(toAppError(response(400, { status: 400, errors })).errors).toEqual(errors);
  });

  it.each([null, '<html>Bad Gateway</html>', { title: 'x' }, { errors: 'nope' }])(
    'toAppError_400WithBody%o_hasNoFieldErrors',
    (body) => {
      expect(toAppError(response(400, body)).errors).toBeUndefined();
    },
  );

  it.each([null, { status: 404, title: 'Not Found' }])(
    'toAppError_404WithBody%o_isNotFound',
    (body) => {
      expect(toAppError(response(404, body)).kind).toBe('notFound');
    },
  );

  it('toAppError_notAnHttpError_isUnknownWithoutItsText', () => {
    const error = toAppError(new Error('secret internals'));

    expect(error).toEqual({
      kind: 'unknown',
      status: 0,
      message: 'Something went wrong. Please try again.',
    });
  });

  it('toAppError_alreadyMapped_returnsItUnchanged', () => {
    const first = toAppError(response(403));

    expect(toAppError(first)).toBe(first);
  });
});
