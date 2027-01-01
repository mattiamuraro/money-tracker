import { describe, it, expect } from 'vitest';
import { projectMonthSpending } from './month-spending-projection';

describe('projectMonthSpending', () => {
  it('extrapolates only everyday spending and adds fixed, extra and pending as they are', () => {
    // 100 € of groceries in 10 days of a 30-day month → 300 €; rent 950 € and a 40 € forecast added once.
    expect(
      projectMonthSpending({
        everyday: 100,
        fixedOrExtra: 950,
        pending: 40,
        dayOfMonth: 10,
        daysInMonth: 30,
      }),
    ).toBe(1290);
  });

  it('does not inflate a fixed cost paid at the start of the month', () => {
    expect(
      projectMonthSpending({
        everyday: 0,
        fixedOrExtra: 950,
        pending: 0,
        dayOfMonth: 1,
        daysInMonth: 31,
      }),
    ).toBe(950);
  });
});
