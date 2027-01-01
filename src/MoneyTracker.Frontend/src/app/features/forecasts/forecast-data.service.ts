import { Injectable, signal, computed, inject } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';
import { TranslationKey } from '../../i18n/translations/en';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { DateUtilService } from '../../shared/services/date-util.service';
import {
  ForecastExpenseDefinition,
  ForecastExpenseFormModel,
  ForecastExpenseRow,
  ForecastIncomeDefinition,
  ForecastIncomeFormModel,
  ForecastIncomeRow,
  ForecastOccurrenceRow,
  ForecastRecurrenceRuleTypeOption,
} from './forecast.models';

/**
 * Manages forecast data state using Angular signals.
 */
@Injectable({ providedIn: 'root' })
export class ForecastDataService {
  private readonly i18n = inject(I18nService);
  readonly recurrenceRuleTypes = signal<ForecastRecurrenceRuleTypeOption[]>([]);
  readonly incomeDefinitions = signal<ForecastIncomeDefinition[]>([]);
  readonly expenseDefinitions = signal<ForecastExpenseDefinition[]>([]);
  readonly incomeRows = signal<ForecastIncomeRow[]>([]);
  readonly expenseRows = signal<ForecastExpenseRow[]>([]);

  readonly rangeDays = signal<number>(30);
  readonly rangeStart = signal<string>(this.getInputDate(new Date()));
  readonly rangeEnd = signal<string>(this.getInputDate(this.addDays(new Date(), 30)));

  readonly isLoading = computed(() => this.pendingLoads() > 0);
  readonly hasLoaded = signal(false);
  private readonly pendingLoads = signal(0);

  readonly incomeTotal = computed(() =>
    this.incomeRows().reduce((total, row) => total + Number(row.amount ?? 0), 0),
  );
  readonly expenseTotal = computed(() =>
    this.expenseRows().reduce((total, row) => total + Number(row.amount ?? 0), 0),
  );
  readonly balance = computed(() => this.incomeTotal() - this.expenseTotal());
  readonly upcomingIncomes = computed(() => this.incomeRows());
  readonly upcomingExpenses = computed(() => this.expenseRows());

  private rangeReloadTimer: ReturnType<typeof setTimeout> | null = null;
  private readonly rangeReloadDelayMs = 250;
  private hasLoadedRecurrenceRuleTypes = false;

  constructor(
    private readonly apiService: MoneyTrackerApiService,
    private readonly dateUtil: DateUtilService,
  ) {}

  async loadRecurrenceRuleTypes(force = false): Promise<void> {
    if (!force && this.hasLoadedRecurrenceRuleTypes && this.recurrenceRuleTypes().length > 0) {
      return;
    }

    try {
      const types = await this.apiService.getForecastRecurrenceRuleTypes();
      const order = ['O', 'D', 'W', 'M', 'Y'];
      const rank = (code: string) => (order.includes(code) ? order.indexOf(code) : order.length);
      this.recurrenceRuleTypes.set(
        [...types].sort((a, b) => rank(a.code) - rank(b.code) || a.name.localeCompare(b.name)),
      );
      this.hasLoadedRecurrenceRuleTypes = true;
    } catch (error) {
      console.error('Failed to load recurrence rule types:', error);
      throw error;
    }
  }

  async loadDefinitions(): Promise<void> {
    this.pendingLoads.update((n) => n + 1);
    try {
      const [incomes, expenses] = await Promise.all([
        this.apiService.getForecastIncomeDefinitions(),
        this.apiService.getForecastExpenseDefinitions(),
      ]);

      this.incomeDefinitions.set(
        [...incomes].sort((a, b) => {
          const dateComparison = a.recurrenceStart.localeCompare(b.recurrenceStart);
          return dateComparison !== 0 ? dateComparison : a.description.localeCompare(b.description);
        }),
      );

      this.expenseDefinitions.set(
        [...expenses].sort((a, b) => {
          const dateComparison = a.recurrenceStart.localeCompare(b.recurrenceStart);
          return dateComparison !== 0 ? dateComparison : a.description.localeCompare(b.description);
        }),
      );
      this.hasLoaded.set(true);
    } catch (error) {
      console.error('Failed to load forecast definitions:', error);
      throw error;
    } finally {
      this.pendingLoads.update((n) => n - 1);
    }
  }

  async loadRows(): Promise<void> {
    try {
      const [incomes, expenses] = await Promise.all([
        this.apiService.getForecastIncomeRows(this.rangeStart(), this.rangeEnd()),
        this.apiService.getForecastExpenseRows(this.rangeStart(), this.rangeEnd()),
      ]);

      this.incomeRows.set([...incomes].sort((a, b) => a.date.localeCompare(b.date)));
      this.expenseRows.set([...expenses].sort((a, b) => a.date.localeCompare(b.date)));
    } catch (error) {
      console.error('Failed to load forecast rows:', error);
      throw error;
    }
  }

  async createIncomeDefinition(model: ForecastIncomeFormModel): Promise<string> {
    const id = await this.apiService.createForecastIncomeDefinition(model);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
    return id;
  }

  async updateIncomeDefinition(id: string, model: ForecastIncomeFormModel): Promise<void> {
    await this.apiService.updateForecastIncomeDefinition(id, model);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
  }

  async deleteIncomeDefinition(id: string): Promise<void> {
    await this.apiService.deleteForecastIncomeDefinition(id);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
  }

  async createExpenseDefinition(model: ForecastExpenseFormModel): Promise<string> {
    const id = await this.apiService.createForecastExpenseDefinition(model);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
    return id;
  }

  async updateExpenseDefinition(id: string, model: ForecastExpenseFormModel): Promise<void> {
    await this.apiService.updateForecastExpenseDefinition(id, model);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
  }

  async deleteExpenseDefinition(id: string): Promise<void> {
    await this.apiService.deleteForecastExpenseDefinition(id);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
  }

  async restoreIncomeDefinition(id: string): Promise<void> {
    await this.apiService.restoreForecastIncomeDefinition(id);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
  }

  async restoreExpenseDefinition(id: string): Promise<void> {
    await this.apiService.restoreForecastExpenseDefinition(id);
    await Promise.all([this.loadDefinitions(), this.loadRows()]);
  }

  async discardIncomeOccurrence(id: string): Promise<void> {
    await this.apiService.discardForecastIncomeOccurrence(id);
  }

  async discardExpenseOccurrence(id: string): Promise<void> {
    await this.apiService.discardForecastExpenseOccurrence(id);
  }

  async reopenIncomeOccurrence(id: string): Promise<void> {
    await this.apiService.reopenForecastIncomeOccurrence(id);
  }

  async reopenExpenseOccurrence(id: string): Promise<void> {
    await this.apiService.reopenForecastExpenseOccurrence(id);
  }

  setDateRange(start: string, end: string): void {
    this.rangeStart.set(start);
    this.rangeEnd.set(end);

    if (this.rangeReloadTimer) {
      clearTimeout(this.rangeReloadTimer);
    }

    this.rangeReloadTimer = setTimeout(() => {
      this.rangeReloadTimer = null;
      void this.loadRows();
    }, this.rangeReloadDelayMs);
  }

  /** Changes the "upcoming" preview window to the next `days` days, starting today. */
  setUpcomingWindow(days: number): void {
    this.rangeDays.set(days);
    const today = new Date();
    this.setDateRange(this.getInputDate(today), this.getInputDate(this.addDays(today, days)));
  }

  /** Friendly name for a recurrence type, e.g. "Monthly". */
  getRecurrenceTypeName(typeId: string): string {
    const type = this.recurrenceRuleTypes().find((t) => t.id === typeId);
    if (!type) return '';
    return isKnownCode(type.code) ? this.i18n.t(`recurrence.${type.code}`) : type.name;
  }

  /** Unit shown next to the interval input, e.g. "months". */
  getRecurrenceUnit(typeId: string, interval: number): string {
    const type = this.recurrenceRuleTypes().find((t) => t.id === typeId);
    if (!type || !isKnownCode(type.code) || type.code === 'O') return '';
    return this.i18n.plural(`unit.${type.code}`, Number(interval) || 0);
  }

  getRecurrenceTypeLabel(typeId: string): string {
    const type = this.recurrenceRuleTypes().find((t) => t.id === typeId);
    return type ? `${type.name} (${type.code})` : typeId;
  }

  isOneTimeRecurrenceType(typeId: string): boolean {
    const type = this.recurrenceRuleTypes().find((t) => t.id === typeId);
    return type?.code === 'O';
  }

  getRecurrenceSummary(typeId: string, interval: number): string {
    const type = this.recurrenceRuleTypes().find((t) => t.id === typeId);
    if (!type || !isKnownCode(type.code)) {
      return this.i18n.t('recurrence.every', { count: interval });
    }
    if (type.code === 'O' || interval <= 1) return this.i18n.t(`recurrence.${type.code}`);
    return this.i18n.t(`recurrence.every${type.code}` as TranslationKey, { count: interval });
  }

  private getInputDate(value: Date): string {
    const timezoneOffset = value.getTimezoneOffset() * 60000;
    return new Date(value.getTime() - timezoneOffset).toISOString().slice(0, 10);
  }

  private addDays(value: Date, days: number): Date {
    const result = new Date(value);
    result.setDate(result.getDate() + days);
    return result;
  }
}

type RecurrenceCode = 'O' | 'D' | 'W' | 'M' | 'Y';
function isKnownCode(code: string): code is RecurrenceCode {
  return ['O', 'D', 'W', 'M', 'Y'].includes(code);
}
