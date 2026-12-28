import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { I18nService } from '../../i18n/i18n.service';
import { TranslatePipe } from '../../i18n/translate.pipe';
import { MonthNavigatorComponent } from '../../shared/components/month-navigator.component';
import { ForecastFacadeService } from '../forecasts/forecast-facade.service';
import { ForecastOccurrenceRow } from '../forecasts/forecast.models';
import { MonthOverviewService } from '../home/month-overview.service';
import { IncomeFacadeService } from '../incomes/income-facade.service';
import { IncomeRow } from '../incomes/income.models';
import { PaymentFacadeService } from './payment-facade.service';
import { PaymentRow } from './payment.models';

type PaymentsPageTab = 'payments' | 'incomes';
type RowStatus = 'recorded' | 'scheduled' | 'pending' | 'overdue';

interface PaymentCategoryBreakdownItem {
  category: string;
  amount: number;
  count: number;
  percentage: number;
  forecastAmount?: number;
}

interface ListItem<T> {
  id: string;
  kind: 'actual' | 'forecast';
  description: string;
  category: string;
  date: string;
  amount: number;
  status: RowStatus;
  isForecastLinked: boolean;
  record?: T;
  occurrence?: ForecastOccurrenceRow;
}

const sumAmounts = (items: { amount: number }[]) =>
  items.reduce((total, item) => total + item.amount, 0);

@Component({
  selector: 'app-payments-page',
  templateUrl: './payments-page.component.html',
  standalone: true,
  imports: [
    CurrencyPipe,
    DatePipe,
    FormsModule,
    RouterLink,
    MonthNavigatorComponent,
    TranslatePipe,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentsPageComponent {
  readonly paymentFacade = inject(PaymentFacadeService);
  readonly incomeFacade = inject(IncomeFacadeService);
  readonly forecastFacade = inject(ForecastFacadeService);
  readonly overview = inject(MonthOverviewService);
  private readonly i18n = inject(I18nService);

  readonly activeTab = signal<PaymentsPageTab>(
    inject(ActivatedRoute).snapshot.queryParamMap.get('tab') === 'incomes' ? 'incomes' : 'payments',
  );
  readonly isPaymentBreakdownCollapsed = signal(true);

  constructor() {
    // Arriving from "Record" on the overview: the form is already prefilled from the forecast.
    const isIncomes = this.activeTab() === 'incomes';
    const prefilled = isIncomes
      ? this.incomeFacade.incomeForm().forecastOccurrenceId
      : this.paymentFacade.paymentForm().forecastOccurrenceId;
    if (prefilled) this.focusField(isIncomes ? 'income-amount' : 'payment-amount');
  }

  readonly selectedMonthLabel = computed(() => {
    const parsed = new Date(`${this.overview.month()}-01T00:00:00`);
    if (Number.isNaN(parsed.getTime())) return this.overview.month();
    return new Intl.DateTimeFormat(this.i18n.locale, { month: 'long', year: 'numeric' }).format(
      parsed,
    );
  });

  // ── Payments list ──
  readonly allPaymentItems = computed(() =>
    this.buildItems<PaymentRow>(
      this.paymentFacade.payments(),
      this.paymentFacade.paymentOccurrences(),
      (payment) => payment.category || this.i18n.t('common.uncategorized'),
    ),
  );

  readonly paymentListItems = computed(() =>
    this.buildItems<PaymentRow>(
      this.paymentFacade.filteredPayments(),
      this.paymentFacade.filteredOccurrences(),
      (payment) => payment.category || this.i18n.t('common.uncategorized'),
    ),
  );

  readonly descriptionSuggestions = computed(() =>
    [...new Set(this.paymentFacade.payments().map((payment) => payment.description))].sort((a, b) =>
      a.localeCompare(b),
    ),
  );

  readonly paymentListTotal = computed(() => sumAmounts(this.paymentListItems()));
  readonly recordedPaymentCount = computed(() => this.paymentFacade.payments().length);
  readonly pendingPaymentCount = computed(() => this.paymentFacade.paymentOccurrences().length);

  // ── Incomes list ──
  readonly allIncomeItems = computed(() =>
    this.buildItems<IncomeRow>(
      this.incomeFacade.incomes(),
      this.incomeFacade.incomeOccurrences(),
      () => '',
    ),
  );

  readonly incomeListItems = computed(() =>
    this.buildItems<IncomeRow>(
      this.incomeFacade.filteredIncomes(),
      this.incomeFacade.filteredOccurrences(),
      () => '',
    ),
  );

  readonly incomeListTotal = computed(() => sumAmounts(this.incomeListItems()));

  readonly showPaymentsSkeleton = computed(
    () => this.paymentFacade.isLoading() && !this.paymentFacade.hasLoaded(),
  );
  readonly showIncomesSkeleton = computed(
    () => this.incomeFacade.isLoading() && !this.incomeFacade.hasLoaded(),
  );

  // ── Category breakdown with month-end projection ──
  readonly isCurrentMonth = computed(() => {
    const now = new Date();
    return (
      this.overview.month() ===
      `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`
    );
  });

  readonly showPaymentForecastColumn = computed(() => this.isCurrentMonth());

  readonly totalPaymentForecast = computed(() => {
    if (!this.showPaymentForecastColumn()) return 0;
    return this.paymentCategoryBreakdown().reduce(
      (total, item) => total + Number(item.forecastAmount ?? 0),
      0,
    );
  });

  readonly paymentCategoryBreakdown = computed<PaymentCategoryBreakdownItem[]>(() => {
    const grouped = new Map<
      string,
      {
        amount: number;
        count: number;
        oneShotAmount: number;
        recurringAmount: number;
        pendingAmount: number;
      }
    >();
    const empty = { amount: 0, count: 0, oneShotAmount: 0, recurringAmount: 0, pendingAmount: 0 };

    for (const payment of this.paymentFacade.payments()) {
      const category = payment.category || this.i18n.t('common.uncategorized');
      const current = grouped.get(category) ?? empty;
      const amount = Number(payment.amount ?? 0);
      grouped.set(category, {
        amount: current.amount + amount,
        count: current.count + 1,
        oneShotAmount: current.oneShotAmount + (payment.isOneShot ? amount : 0),
        recurringAmount: current.recurringAmount + (payment.isOneShot ? 0 : amount),
        pendingAmount: current.pendingAmount,
      });
    }

    for (const occurrence of this.paymentFacade.paymentOccurrences()) {
      const category = occurrence.category || this.i18n.t('common.uncategorized');
      const current = grouped.get(category) ?? empty;
      const amount = Number(occurrence.amount ?? 0);
      grouped.set(category, {
        ...current,
        amount: current.amount + amount,
        count: current.count + 1,
        pendingAmount: current.pendingAmount + amount,
      });
    }

    const total = Array.from(grouped.values()).reduce((sum, item) => sum + item.amount, 0);
    const today = new Date();
    const currentDayOfMonth = Math.max(today.getDate(), 1);
    const daysInCurrentMonth = new Date(today.getFullYear(), today.getMonth() + 1, 0).getDate();

    return Array.from(grouped.entries())
      .map(([category, values]) => ({
        category,
        amount: values.amount,
        count: values.count,
        percentage: total > 0 ? (values.amount / total) * 100 : 0,
        forecastAmount: this.isCurrentMonth()
          ? values.pendingAmount +
            values.oneShotAmount +
            (values.recurringAmount / currentDayOfMonth) * daysInCurrentMonth
          : undefined,
      }))
      .sort((left, right) => right.amount - left.amount);
  });

  setActiveTab(tab: PaymentsPageTab): void {
    this.activeTab.set(tab);
  }

  onTabKeydown(event: KeyboardEvent): void {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
    event.preventDefault();
    const next: PaymentsPageTab = this.activeTab() === 'payments' ? 'incomes' : 'payments';
    this.setActiveTab(next);
    document.getElementById(`tab-${next}`)?.focus();
  }

  togglePaymentBreakdown(): void {
    this.isPaymentBreakdownCollapsed.update((v) => !v);
  }

  // ── Row actions ──
  editPayment(item: ListItem<PaymentRow>): void {
    if (!item.record) return;
    this.paymentFacade.startPaymentEdit(item.record);
    this.focusField('payment-description');
  }

  recordPendingExpense(item: ListItem<PaymentRow>): void {
    if (!item.occurrence) return;
    this.paymentFacade.startPaymentFromOccurrence(item.occurrence);
    this.focusField('payment-amount');
  }

  discardPendingExpense(item: ListItem<PaymentRow>): void {
    if (item.occurrence) void this.forecastFacade.discardForecastOccurrence(item.occurrence, false);
  }

  editIncome(item: ListItem<IncomeRow>): void {
    if (!item.record) return;
    this.incomeFacade.startIncomeEdit(item.record);
    this.focusField('income-description');
  }

  recordPendingIncome(item: ListItem<IncomeRow>): void {
    if (!item.occurrence) return;
    this.incomeFacade.startIncomeFromOccurrence(item.occurrence);
    this.focusField('income-amount');
  }

  discardPendingIncome(item: ListItem<IncomeRow>): void {
    if (item.occurrence) void this.forecastFacade.discardForecastOccurrence(item.occurrence, true);
  }

  isEditingRow(item: ListItem<{ id: string }>, editingId: string | null): boolean {
    return item.kind === 'actual' && !!editingId && item.record?.id === editingId;
  }

  isRecordingRow(item: ListItem<unknown>, occurrenceId: string | null | undefined): boolean {
    return item.kind === 'forecast' && !!occurrenceId && item.occurrence?.id === occurrenceId;
  }

  statusLabel(status: RowStatus): string {
    switch (status) {
      case 'scheduled':
        return this.i18n.t('status.scheduled');
      case 'pending':
        return this.i18n.t('status.pending');
      case 'overdue':
        return this.i18n.t('status.overdue');
      default:
        return '';
    }
  }

  /** Brings the editor into view and focuses the most useful field. */
  private focusField(id: string): void {
    setTimeout(() => {
      const element = document.getElementById(id) as HTMLInputElement | null;
      if (!element) return;
      element.closest('form')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      element.focus({ preventScroll: true });
      element.select?.();
    });
  }

  private buildItems<
    T extends {
      id: string;
      description: string;
      amount: number | null;
      date: string;
      forecastOccurrenceId?: string | null;
    },
  >(
    records: T[],
    occurrences: ForecastOccurrenceRow[],
    categoryOf: (record: T) => string,
  ): ListItem<T>[] {
    const today = toInputDate(new Date());

    const actualItems: ListItem<T>[] = records.map((record) => ({
      id: `actual-${record.id}`,
      kind: 'actual',
      description: record.description,
      category: categoryOf(record),
      date: record.date,
      amount: Number(record.amount ?? 0),
      status: record.date.slice(0, 10) > today ? 'scheduled' : 'recorded',
      isForecastLinked: Boolean(record.forecastOccurrenceId),
      record,
    }));

    const forecastItems: ListItem<T>[] = occurrences.map((occurrence) => ({
      id: `forecast-${occurrence.id}`,
      kind: 'forecast',
      description: occurrence.description,
      category: occurrence.category || this.i18n.t('common.uncategorized'),
      date: occurrence.expectedDate,
      amount: Number(occurrence.amount ?? 0),
      status: occurrence.expectedDate.slice(0, 10) < today ? 'overdue' : 'pending',
      isForecastLinked: true,
      occurrence,
    }));

    return [...actualItems, ...forecastItems].sort((left, right) => {
      const dateComparison = left.date.slice(0, 10).localeCompare(right.date.slice(0, 10));
      if (dateComparison !== 0) return dateComparison;
      if (left.kind !== right.kind) return left.kind === 'forecast' ? -1 : 1;
      return left.description.localeCompare(right.description);
    });
  }
}

function toInputDate(value: Date): string {
  return `${value.getFullYear()}-${String(value.getMonth() + 1).padStart(2, '0')}-${String(value.getDate()).padStart(2, '0')}`;
}
