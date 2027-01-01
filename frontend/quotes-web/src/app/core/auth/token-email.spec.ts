import { fakeToken } from './fake-token';
import { emailFromToken, userIdFromToken } from './token-email';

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

describe('userIdFromToken', () => {
  it('userIdFromToken_apiShapedToken_returnsTheSubject', () => {
    expect(userIdFromToken(fakeToken('ada@quotes.local', 'user-7'))).toBe('user-7');
  });

  // The last one has a number as its sub.
  it.each(['', 'abc', 'a.%%%.c', 'a.bnVsbA.c', 'a.eyJzdWIiOjF9.c'])(
    'userIdFromToken_unreadable_%s_returnsEmpty',
    (token) => {
      expect(userIdFromToken(token)).toBe('');
    },
  );
});
