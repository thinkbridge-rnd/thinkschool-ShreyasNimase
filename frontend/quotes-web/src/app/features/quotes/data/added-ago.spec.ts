import { addedAgo } from './added-ago';

describe('addedAgo', () => {
  // Built from local time, so the cases hold in any time zone.
  const at = (year: number, month: number, day: number, hour = 12, minute = 0): Date =>
    new Date(year, month - 1, day, hour, minute);
  const now = at(2026, 6, 15, 11);

  it.each([
    ['earlierToday', at(2026, 6, 15, 0, 5), 'Added today'],
    ['lateYesterday', at(2026, 6, 14, 23, 55), 'Added yesterday'],
    ['yesterdayUnder24HoursAgo', at(2026, 6, 14, 17), 'Added yesterday'],
    ['twoDaysAgoUnder48HoursAgo', at(2026, 6, 13, 17), 'Added 2d ago'],
    ['days29', at(2026, 5, 17), 'Added 29d ago'],
    ['days30', at(2026, 5, 16), 'Added 1mo ago'],
    ['days363', at(2025, 6, 17), 'Added 11mo ago'],
    ['days365', at(2025, 6, 15), 'Added 1y ago'],
    ['threeYears', at(2023, 6, 15), 'Added 3y ago'],
    ['futureDate', at(2026, 7, 1), 'Added today'],
  ])('addedAgo_%s_returnsTheCalendarDayText', (_name, created, expected) => {
    expect(addedAgo(created.toISOString(), now)).toBe(expected);
  });

  it('addedAgo_valueWithoutZone_isTreatedAsUtc', () => {
    expect(addedAgo('2026-06-10T12:00:00', now)).toBe(addedAgo('2026-06-10T12:00:00Z', now));
  });
});
