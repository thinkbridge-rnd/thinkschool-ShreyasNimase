import { parseUtc } from './parse-utc';

const DAY_MS = 86_400_000;

// Counts the viewer's calendar days, not 24-hour periods; UTC here avoids DST-length days.
function dayNumber(date: Date): number {
  return Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()) / DAY_MS;
}

export function addedAgo(createdAtUtc: string, now: Date): string {
  const days = dayNumber(now) - dayNumber(parseUtc(createdAtUtc));
  // A future date means the clocks disagree, so it reads as today.
  if (days < 1) {
    return 'Added today';
  }
  if (days === 1) {
    return 'Added yesterday';
  }
  if (days < 30) {
    return `Added ${days}d ago`;
  }
  if (days < 365) {
    return `Added ${Math.min(Math.floor(days / 30), 11)}mo ago`;
  }
  return `Added ${Math.floor(days / 365)}y ago`;
}
