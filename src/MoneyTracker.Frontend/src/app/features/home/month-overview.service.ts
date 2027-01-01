import { Injectable, computed, inject, signal } from '@angular/core';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { I18nService } from '../../i18n/i18n.service';
import { ForecastOccurrenceRow } from '../forecasts/forecast.models';
import { IncomeFacadeService } from '../incomes/income-facade.service';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import { BudgetFacadeService } from '../forecasts/budgets/budget-facade.service';
import { isBudgetMonthOpen, remainingBudgetReserve } from '../forecasts/budgets/budget-reserve';

export interface PendingItem {
  occurrence: ForecastOccurrenceRow;
  isIncome: boolean;
  isOverdue: boolean;
}

export interface CategorySpend {
  category: string;
  actual: number;
  pending: number;
  share: number;
}

const sum = (values: { amount: number | null | undefined }[]) =>
  values.reduce((total, item) => total + Number(item.amount ?? 0), 0);

const toDateInput = (date: Date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
const todayInput = () => toDateInput(new Date());

/** Number of days (today included) covered by the "coming up" view. */
export const UPCOMING_DAYS = 7;

/**
 * Month-level figures shared by the overview and the transactions page.
 * "Actual" values are recorded transactions; "pending" values are forecast occurrences
 * not yet recorded or discarded. Payments and incomes always share the selected month.
 * "Budget reserve" is what is left of the monthly budgets: generic spending still expected.
 */
@Injectable({ providedIn: 'root' })
export class MonthOverviewService {
  private readonly payments = inject(PaymentFacadeService);
  private readonly incomes = inject(IncomeFacadeService);
  private readonly budgets = inject(BudgetFacadeService);
  private readonly api = inject(MoneyTrackerApiService);
  private readonly i18n = inject(I18nService);

  /** Pending forecasts from today to today + 6 days, independent of the selected month. */
  readonly upcomingItems = signal<PendingItem[]>([]);
  readonly upcomingLoaded = signal(false);
  readonly upcomingError = signal<string | null>(null);
  private upcomingRequest = 0;

  readonly month = computed(() => this.payments.selectedMonth());
  readonly isLoading = computed(() => this.payments.isLoading() || this.incomes.isLoading());
  readonly hasLoaded = computed(() => this.payments.hasLoaded() && this.incomes.hasLoaded());

  readonly actualIncome = computed(() => sum(this.incomes.incomes()));
  readonly pendingIncome = computed(() => sum(this.incomes.incomeOccurrences()));
  readonly actualExpenses = computed(() => sum(this.payments.payments()));
  readonly pendingExpenses = computed(() => sum(this.payments.paymentOccurrences()));
  /** Left of the budgets in the selected month (eroded by its payments); 0 once the month is over. */
  readonly budgetReserve = computed(() =>
    isBudgetMonthOpen(this.month())
      ? remainingBudgetReserve(this.budgets.budgets(), this.payments.payments())
      : 0,
  );
  readonly actualNet = computed(() => this.actualIncome() - this.actualExpenses());
  readonly projectedNet = computed(
    () =>
      this.actualIncome() +
      this.pendingIncome() -
      this.actualExpenses() -
      this.pendingExpenses() -
      this.budgetReserve(),
  );

  readonly pendingItems = computed<PendingItem[]>(() => {
    const today = todayInput();
    const toItem = (occurrence: ForecastOccurrenceRow, isIncome: boolean): PendingItem => ({
      occurrence,
      isIncome,
      isOverdue: occurrence.expectedDate.slice(0, 10) < today,
    });

    return [
      ...this.payments.paymentOccurrences().map((o) => toItem(o, false)),
      ...this.incomes.incomeOccurrences().map((o) => toItem(o, true)),
    ].sort((a, b) => a.occurrence.expectedDate.localeCompare(b.occurrence.expectedDate));
  });

  readonly overdueCount = computed(
    () => this.pendingItems().filter((item) => item.isOverdue).length,
  );

  readonly categorySpend = computed<CategorySpend[]>(() => {
    const grouped = new Map<string, { actual: number; pending: number }>();
    const add = (category: string | null | undefined, actual: number, pending: number) => {
      const key = category || this.i18n.t('common.uncategorized');
      const current = grouped.get(key) ?? { actual: 0, pending: 0 };
      grouped.set(key, { actual: current.actual + actual, pending: current.pending + pending });
    };

    for (const payment of this.payments.payments())
      add(payment.category, Number(payment.amount ?? 0), 0);
    for (const occurrence of this.payments.paymentOccurrences())
      add(occurrence.category, 0, Number(occurrence.amount ?? 0));

    const largest = Math.max(0, ...Array.from(grouped.values()).map((v) => v.actual + v.pending));
    return Array.from(grouped.entries())
      .map(([category, values]) => ({
        category,
        actual: values.actual,
        pending: values.pending,
        share: largest > 0 ? ((values.actual + values.pending) / largest) * 100 : 0,
      }))
      .sort((a, b) => b.actual + b.pending - (a.actual + a.pending));
  });

  readonly recentPayments = computed(() =>
    [...this.payments.payments()]
      .sort((a, b) => b.date.localeCompare(a.date) || b.id.localeCompare(a.id))
      .slice(0, 5),
  );

  async loadUpcoming(): Promise<void> {
    const request = ++this.upcomingRequest;
    const start = new Date();
    const end = new Date(
      start.getFullYear(),
      start.getMonth(),
      start.getDate() + UPCOMING_DAYS - 1,
    );
    const [startDate, endDate] = [toDateInput(start), toDateInput(end)];

    try {
      const [expenses, incomes] = await Promise.all([
        this.api.getForecastExpenseRows(startDate, endDate),
        this.api.getForecastIncomeRows(startDate, endDate),
      ]);
      if (request !== this.upcomingRequest) return;

      const toItem = (
        row: {
          id: string;
          forecastDefinitionId: string;
          description: string;
          amount: number;
          date: string;
        },
        isIncome: boolean,
        category?: { paymentCategoryId?: string | null; category?: string | null },
      ): PendingItem => ({
        isIncome,
        isOverdue: false,
        occurrence: {
          id: row.id,
          forecastDefinitionId: row.forecastDefinitionId,
          description: row.description,
          amount: Number(row.amount ?? 0),
          expectedDate: row.date.slice(0, 10),
          isIncome,
          paymentCategoryId: category?.paymentCategoryId ?? null,
          category: category?.category ?? null,
        },
      });

      this.upcomingItems.set(
        [
          ...expenses.map((row) => toItem(row, false, row)),
          ...incomes.map((row) => toItem(row, true)),
        ]
          .filter((item) => {
            const date = item.occurrence.expectedDate;
            return date >= startDate && date <= endDate;
          })
          .sort((a, b) => a.occurrence.expectedDate.localeCompare(b.occurrence.expectedDate)),
      );
      this.upcomingError.set(null);
    } catch {
      if (request !== this.upcomingRequest) return;
      this.upcomingError.set(this.i18n.t('errors.loadUpcoming'));
    } finally {
      if (request === this.upcomingRequest) this.upcomingLoaded.set(true);
    }
  }

  setMonth(month: string): void {
    if (!month) return;
    if (month !== this.payments.selectedMonth()) this.payments.onMonthChanged(month);
    if (month !== this.incomes.selectedMonth()) this.incomes.onMonthChanged(month);
  }
}
