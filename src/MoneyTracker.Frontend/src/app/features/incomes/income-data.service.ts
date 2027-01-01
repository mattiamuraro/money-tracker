import { Injectable, signal, computed, inject } from '@angular/core';
import { NotificationService } from '../../shared/services/notification.service';
import { I18nService } from '../../i18n/i18n.service';
import { getApiErrorMessage, isUnauthorizedError } from '../../shared/utils/api-error';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { IncomeFormModel, IncomeQuery, IncomeRow } from './income.models';
import { ForecastOccurrenceRow, OccurrenceDeleteAction } from '../forecasts/forecast.models';

/**
 * Manages income data state using Angular signals.
 */
@Injectable({ providedIn: 'root' })
export class IncomeDataService {
  readonly incomes = signal<IncomeRow[]>([]);
  readonly incomeOccurrences = signal<ForecastOccurrenceRow[]>([]);
  readonly selectedMonth = signal<string>(this.getCurrentMonthInput());

  /** True while month data is being fetched. */
  readonly isLoading = computed(() => this.pendingLoads() > 0 || this.reloadScheduled());
  /** Becomes true after the first successful month load (avoids flashing empty states). */
  readonly hasLoaded = signal(false);
  private readonly pendingLoads = signal(0);
  /** A month change is waiting for its debounced reload: the list is stale. */
  private readonly reloadScheduled = signal(false);
  private readonly notifications = inject(NotificationService);
  private readonly i18n = inject(I18nService);
  readonly descriptionFilter = signal<string>('');
  readonly minAmount = signal<number | null>(null);
  readonly maxAmount = signal<number | null>(null);

  readonly filteredIncomes = computed(() => this.applyIncomeFilters());
  readonly filteredOccurrences = computed(() => this.applyOccurrenceFilters());
  readonly incomeTotal = computed(() =>
    this.incomes().reduce((total, i) => total + Number(i.amount ?? 0), 0),
  );

  private readonly pageSize = 100;
  private monthReloadTimer: ReturnType<typeof setTimeout> | null = null;
  private readonly monthReloadDelayMs = 250;

  constructor(private readonly apiService: MoneyTrackerApiService) {}

  async loadIncomes(): Promise<void> {
    this.pendingLoads.update((n) => n + 1);
    const month = this.selectedMonth();
    try {
      const baseQuery: IncomeQuery = {
        month,
        pageNumber: 1,
        pageSize: this.pageSize,
        sortBy: 'Date',
        sortOrder: 'asc',
      };

      const firstPage = await this.apiService.getIncomes(baseQuery);
      const allItems = [...firstPage.items];
      const totalPages = Math.max(1, Math.ceil(firstPage.totalItems / this.pageSize));

      for (let page = 2; page <= totalPages; page++) {
        const nextPage = await this.apiService.getIncomes({ ...baseQuery, pageNumber: page });
        allItems.push(...nextPage.items);
      }

      // Ignore responses for a month the user already navigated away from.
      if (month !== this.selectedMonth()) return;
      this.incomes.set([...allItems].sort((a, b) => a.date.localeCompare(b.date)));
      this.hasLoaded.set(true);
    } catch (error) {
      console.error('Failed to load incomes:', error);
      throw error;
    } finally {
      this.pendingLoads.update((n) => n - 1);
    }
  }

  async loadIncomeOccurrences(): Promise<void> {
    this.pendingLoads.update((n) => n + 1);
    const month = this.selectedMonth();
    try {
      const occurrences = await this.apiService.getForecastIncomeOccurrences(month);
      // Ignore responses for a month the user already navigated away from.
      if (month !== this.selectedMonth()) return;
      this.incomeOccurrences.set(
        [...occurrences].sort((a, b) => a.expectedDate.localeCompare(b.expectedDate)),
      );
    } catch (error) {
      console.error('Failed to load income occurrences:', error);
      throw error;
    } finally {
      this.pendingLoads.update((n) => n - 1);
    }
  }

  async createIncome(model: IncomeFormModel): Promise<string> {
    const id = await this.apiService.createIncome(model);
    await Promise.all([this.loadIncomes(), this.loadIncomeOccurrences()]);
    return id;
  }

  async updateIncome(id: string, model: IncomeFormModel): Promise<void> {
    await this.apiService.updateIncome(id, model);
    await Promise.all([this.loadIncomes(), this.loadIncomeOccurrences()]);
  }

  async deleteIncome(id: string, occurrenceAction?: OccurrenceDeleteAction): Promise<void> {
    await this.apiService.deleteIncome(id, occurrenceAction);
    await Promise.all([this.loadIncomes(), this.loadIncomeOccurrences()]);
  }

  async restoreIncome(id: string): Promise<void> {
    await this.apiService.restoreIncome(id);
    await Promise.all([this.loadIncomes(), this.loadIncomeOccurrences()]);
  }

  setSelectedMonth(month: string): void {
    this.selectedMonth.set(month);
    this.scheduleMonthReload();
  }

  setDescriptionFilter(description: string): void {
    this.descriptionFilter.set(description);
  }

  setAmountRange(min: number | null, max: number | null): void {
    this.minAmount.set(min);
    this.maxAmount.set(max);
  }

  /** Clears list filters. The selected month is left untouched. */
  resetFilters(): void {
    this.descriptionFilter.set('');
    this.minAmount.set(null);
    this.maxAmount.set(null);
  }

  /** Reloads the selected month, reporting failures to the user instead of failing silently. */
  async reloadMonth(): Promise<void> {
    try {
      await Promise.all([this.loadIncomes(), this.loadIncomeOccurrences()]);
    } catch (error) {
      if (!isUnauthorizedError(error)) {
        this.notifications.error(getApiErrorMessage(error, this.i18n.t('errors.loadIncomes')));
      }
    }
  }

  private scheduleMonthReload(): void {
    if (this.monthReloadTimer) {
      clearTimeout(this.monthReloadTimer);
    }

    this.reloadScheduled.set(true);
    this.monthReloadTimer = setTimeout(() => {
      this.monthReloadTimer = null;
      this.reloadScheduled.set(false);
      void this.reloadMonth();
    }, this.monthReloadDelayMs);
  }

  private applyIncomeFilters(): IncomeRow[] {
    const descFilter = this.descriptionFilter().toLowerCase().trim();
    const minAmt = this.minAmount();
    const maxAmt = this.maxAmount();

    return this.incomes().filter((i) => {
      if (descFilter && !i.description.toLowerCase().includes(descFilter)) return false;
      const amount = Number(i.amount ?? 0);
      if (minAmt !== null && amount < minAmt) return false;
      if (maxAmt !== null && amount > maxAmt) return false;
      return true;
    });
  }

  private applyOccurrenceFilters(): ForecastOccurrenceRow[] {
    const descFilter = this.descriptionFilter().toLowerCase().trim();
    const minAmt = this.minAmount();
    const maxAmt = this.maxAmount();

    return this.incomeOccurrences().filter((o) => {
      if (descFilter && !o.description.toLowerCase().includes(descFilter)) return false;
      const amount = Number(o.amount ?? 0);
      if (minAmt !== null && amount < minAmt) return false;
      if (maxAmt !== null && amount > maxAmt) return false;
      return true;
    });
  }

  private getCurrentMonthInput(): string {
    const timezoneOffset = new Date().getTimezoneOffset() * 60000;
    return new Date(Date.now() - timezoneOffset).toISOString().slice(0, 7);
  }
}
