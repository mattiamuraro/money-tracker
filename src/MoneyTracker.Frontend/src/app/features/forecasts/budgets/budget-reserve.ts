import { Budget } from './budget.models';

/** Payment fields that decide whether it erodes a budget. */
export interface BudgetErodingPayment {
  paymentCategoryId: string;
  forecastOccurrenceId?: string | null;
  amount: number | null | undefined;
}

/** True while `month` (`YYYY-MM`) still has days after `today`, i.e. its budgets can still be spent. */
export function isBudgetMonthOpen(month: string, today = new Date()): boolean {
  const current = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}`;
  if (month !== current) return month > current;
  const daysInMonth = new Date(today.getFullYear(), today.getMonth() + 1, 0).getDate();
  return today.getDate() < daysInMonth;
}

/**
 * Generic spending still expected in a month: what is left of every budget, never below zero.
 * As in the cash projection, budgets come on top of forecasts: payments recorded from a forecast
 * do not erode them. `payments` must be the payments of that month only.
 */
export function remainingBudgetReserve(
  budgets: Pick<Budget, 'monthlyAmount' | 'categories'>[],
  payments: BudgetErodingPayment[],
): number {
  const spentByCategory = new Map<string, number>();
  for (const payment of payments) {
    if (payment.forecastOccurrenceId) continue;
    const id = payment.paymentCategoryId;
    spentByCategory.set(id, (spentByCategory.get(id) ?? 0) + Number(payment.amount ?? 0));
  }

  return budgets.reduce((total, budget) => {
    const spent = budget.categories.reduce((s, c) => s + (spentByCategory.get(c.id) ?? 0), 0);
    return total + Math.max(0, Number(budget.monthlyAmount) - spent);
  }, 0);
}
