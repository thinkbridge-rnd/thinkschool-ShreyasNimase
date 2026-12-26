import { fakeToken } from './fake-token';
import { emailFromToken } from './token-email';

describe('emailFromToken', () => {
  it('emailFromToken_apiShapedToken_returnsTheEmail', () => {
    expect(emailFromToken(fakeToken('ada+q@quotes.local'))).toBe('ada+q@quotes.local');
  });

  it.each(['', 'abc', 'a.%%%.c', 'a.bnVsbA.c', 'a.eyJlbWFpbCI6MX0.c'])(
    'emailFromToken_unreadable_%s_returnsEmpty',
    (token) => {
      expect(emailFromToken(token)).toBe('');
    },
  );
});
