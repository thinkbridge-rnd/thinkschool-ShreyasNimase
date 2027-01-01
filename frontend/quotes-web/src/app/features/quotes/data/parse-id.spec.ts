import { parseId } from './parse-id';

describe('parseId', () => {
  it.each([
    ['1', 1],
    ['42', 42],
    ['2147483647', 2147483647],
  ])('parseId_positiveWholeNumber_returnsIt (%s)', (raw, expected) => {
    expect(parseId(raw)).toBe(expected);
  });

  it.each([['abc'], ['0'], ['-1'], ['1.5'], [''], [' 1'], ['1e3'], ['01'], ['2147483648']])(
    'parseId_notAValidId_returnsNull (%s)',
    (raw) => {
      expect(parseId(raw)).toBeNull();
    },
  );
});
