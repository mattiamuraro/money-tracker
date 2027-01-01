import { describe, expect, it } from 'vitest';
import { isBudgetMonthOpen, remainingBudgetReserve } from './budget-reserve';

const food = { monthlyAmount: 400, categories: [{ id: 'groceries', name: 'Groceries' }] };
const home = {
  monthlyAmount: 150,
  categories: [
    { id: 'house', name: 'House' },
    { id: 'misc', name: 'Misc' },
  ],
};

describe('remainingBudgetReserve', () => {
  it('adds what is left of every budget, eroded only by its own categories', () => {
    const reserve = remainingBudgetReserve(
      [food, home],
      [
        { paymentCategoryId: 'groceries', amount: 120 },
        { paymentCategoryId: 'house', amount: 30 },
        { paymentCategoryId: 'misc', amount: 20 },
        { paymentCategoryId: 'rent', amount: 900 },
      ],
    );
    expect(reserve).toBe(280 + 100);
  });

  it('ignores payments recorded from a forecast and never goes below zero', () => {
    const reserve = remainingBudgetReserve(
      [food, home],
      [
        { paymentCategoryId: 'groceries', amount: 500 },
        { paymentCategoryId: 'house', amount: 150, forecastOccurrenceId: 'occ-1' },
      ],
    );
    expect(reserve).toBe(0 + 150);
  });
});

describe('isBudgetMonthOpen', () => {
  const today = new Date(2027, 0, 15);

  it('is open for the current and future months, closed for past ones', () => {
    expect(isBudgetMonthOpen('2027-01', today)).toBe(true);
    expect(isBudgetMonthOpen('2027-03', today)).toBe(true);
    expect(isBudgetMonthOpen('2026-12', today)).toBe(false);
  });

  it('closes the current month on its last day, like the cash projection', () => {
    expect(isBudgetMonthOpen('2027-01', new Date(2027, 0, 31))).toBe(false);
  });
});
