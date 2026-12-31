/**
 * Month-end projection of a spending category for the current month.
 * - Everyday spending (payments without the "fixed cost or extra" flag) goes on at the same pace:
 *   spent so far ÷ days elapsed × days in the month.
 * - Fixed costs and extra expenses (flagged, `isOneShot`) do not repeat: they are added as they are.
 * - Pending forecast occurrences are added as they are.
 */
export function projectMonthSpending(values: {
  everyday: number;
  fixedOrExtra: number;
  pending: number;
  dayOfMonth: number;
  daysInMonth: number;
}): number {
  const daysElapsed = Math.max(values.dayOfMonth, 1);
  return (
    (values.everyday / daysElapsed) * values.daysInMonth + values.fixedOrExtra + values.pending
  );
}
