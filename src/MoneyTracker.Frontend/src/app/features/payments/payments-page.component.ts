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
import { projectMonthSpending } from './month-spending-projection';
import { AmazonFacadeService } from '../amazon/amazon-facade.service';
import { AmazonReconciliationComponent } from '../amazon/amazon-reconciliation.component';
import { ImportPageComponent } from '../import/import-page.component';

type PaymentsPageTab = 'payments' | 'incomes' | 'import';
const TABS: PaymentsPageTab[] = ['payments', 'incomes', 'import'];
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
    AmazonReconciliationComponent,
    ImportPageComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentsPageComponent {
  readonly paymentFacade = inject(PaymentFacadeService);
  readonly incomeFacade = inject(IncomeFacadeService);
  readonly forecastFacade = inject(ForecastFacadeService);
  readonly overview = inject(MonthOverviewService);
  private readonly i18n = inject(I18nService);

  /** Amazon reconciliation: part of the expenses, opened from their list (count of pending charges). */
  readonly amazonFacade = inject(AmazonFacadeService);

  private readonly queryParams = inject(ActivatedRoute).snapshot.queryParamMap;
  private readonly requestedTab = this.queryParams.get('tab');
  readonly activeTab = signal<PaymentsPageTab>(
    TABS.find((tab) => tab === this.requestedTab) ?? 'payments',
  );
  readonly isPaymentBreakdownCollapsed = signal(true);
  /** The expenses tab shows the Amazon reconciliation wizard instead of the list (`?view=amazon`). */
  readonly amazonOpen = signal(
    this.activeTab() === 'payments' && this.queryParams.get('view') === 'amazon',
  );

  constructor() {
    // Arriving from "Record" on the overview: the form is already prefilled from the forecast.
    const isIncomes = this.activeTab() === 'incomes';
    const prefilled = isIncomes
      ? this.incomeFacade.incomeForm().forecastOccurrenceId
      : this.paymentFacade.paymentForm().forecastOccurrenceId;
    if (prefilled) this.focusField(isIncomes ? 'income-amount' : 'payment-amount');
    void this.amazonFacade.ensureLoaded();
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
        fixedOrExtraAmount: number;
        everydayAmount: number;
        pendingAmount: number;
      }
    >();
    const empty = {
      amount: 0,
      count: 0,
      fixedOrExtraAmount: 0,
      everydayAmount: 0,
      pendingAmount: 0,
    };

    for (const payment of this.paymentFacade.payments()) {
      const category = payment.category || this.i18n.t('common.uncategorized');
      const current = grouped.get(category) ?? empty;
      const amount = Number(payment.amount ?? 0);
      grouped.set(category, {
        amount: current.amount + amount,
        count: current.count + 1,
        fixedOrExtraAmount: current.fixedOrExtraAmount + (payment.isOneShot ? amount : 0),
        everydayAmount: current.everydayAmount + (payment.isOneShot ? 0 : amount),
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
          ? projectMonthSpending({
              everyday: values.everydayAmount,
              fixedOrExtra: values.fixedOrExtraAmount,
              pending: values.pendingAmount,
              dayOfMonth: currentDayOfMonth,
              daysInMonth: daysInCurrentMonth,
            })
          : undefined,
      }))
      .sort((left, right) => right.amount - left.amount);
  });

  setActiveTab(tab: PaymentsPageTab): void {
    this.activeTab.set(tab);
  }

  /** After an Excel import the month's totals and lists must include the new rows. */
  onImported(): void {
    void this.paymentFacade.loadAll(true);
    void this.incomeFacade.loadAll();
  }

  onTabKeydown(event: KeyboardEvent): void {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
    event.preventDefault();
    const step = event.key === 'ArrowRight' ? 1 : TABS.length - 1;
    const next = TABS[(TABS.indexOf(this.activeTab()) + step) % TABS.length];
    this.setActiveTab(next);
    document.getElementById(`tab-${next}`)?.focus();
  }

  openAmazon(): void {
    this.amazonOpen.set(true);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  closeAmazon(): void {
    this.amazonOpen.set(false);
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
