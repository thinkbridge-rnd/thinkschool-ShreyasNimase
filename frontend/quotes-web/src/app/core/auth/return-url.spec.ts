import { safeReturnUrl } from './return-url';

describe('safeReturnUrl', () => {
  it.each([
    ['/quotes', '/quotes'],
    ['/quotes/1', '/quotes/1'],
    ['/quotes/1?x=1', '/quotes/1?x=1'],
  ])('safeReturnUrl_internalPath_keepsIt (%s)', (url, expected) => {
    expect(safeReturnUrl(url)).toBe(expected);
  });

  it.each([
    ['//evil.example'],
    ['//evil.example/quotes'],
    ['https://evil.example'],
    ['javascript:alert(1)'],
    ['evil.example'],
    [''],
  ])('safeReturnUrl_hostileOrExternalValue_fallsBackToRoot (%s)', (url) => {
    expect(safeReturnUrl(url)).toBe('/');
  });

  it('safeReturnUrl_null_fallsBackToRoot', () => {
    expect(safeReturnUrl(null)).toBe('/');
  });
});
