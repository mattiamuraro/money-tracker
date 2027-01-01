import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { I18nService } from '../../i18n/i18n.service';
import { TranslatePipe } from '../../i18n/translate.pipe';
import { TranslationKey } from '../../i18n/translations/en';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import { BudgetFacadeService } from './budgets/budget-facade.service';
import { ForecastBudgetsPanelComponent } from './budgets/forecast-budgets-panel.component';
import { ForecastFacadeService } from './forecast-facade.service';
import { ForecastExpenseDefinition, ForecastIncomeDefinition } from './forecast.models';

const tabs = ['expenses', 'incomes', 'budgets'] as const;
type ForecastPageTab = (typeof tabs)[number];

/** Case- and accent-insensitive form used by the definition search. */
const normalize = (value: string | null | undefined) =>
  (value ?? '')
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase()
    .trim();

const matches = (query: string, ...fields: (string | null | undefined)[]) => {
  const terms = normalize(query).split(/\s+/).filter(Boolean);
  const haystack = fields.map(normalize).join(' ');
  return terms.every((term) => haystack.includes(term));
};

@Component({
  selector: 'app-forecasts-page',
  templateUrl: './forecasts-page.component.html',
  standalone: true,
  imports: [
    CurrencyPipe,
    DatePipe,
    FormsModule,
    RouterLink,
    TranslatePipe,
    ForecastBudgetsPanelComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForecastsPageComponent {
  readonly forecastFacade = inject(ForecastFacadeService);
  readonly paymentFacade = inject(PaymentFacadeService);
  readonly budgetFacade = inject(BudgetFacadeService);
  private readonly i18n = inject(I18nService);

  /** `?tab=budgets` opens a tab directly (e.g. from the projection card). */
  readonly activeTab = signal<ForecastPageTab>(
    tabs.find((tab) => tab === inject(ActivatedRoute).snapshot.queryParamMap.get('tab')) ??
      'expenses',
  );

  constructor() {
    void this.budgetFacade.load();
  }
  readonly windowOptions: { days: number; label: TranslationKey }[] = [
    { days: 30, label: 'forecasts.window30' },
    { days: 90, label: 'forecasts.window90' },
    { days: 365, label: 'forecasts.window365' },
  ];

  readonly expenseSearch = signal('');
  readonly incomeSearch = signal('');

  /** Recurring expenses matching the search (description or category). */
  readonly filteredExpenseDefinitions = computed(() => {
    const query = this.expenseSearch();
    const definitions = this.forecastFacade.expenseDefinitions();
    return query.trim()
      ? definitions.filter((d) => matches(query, d.description, d.category))
      : definitions;
  });

  /** Recurring incomes matching the search (description). */
  readonly filteredIncomeDefinitions = computed(() => {
    const query = this.incomeSearch();
    const definitions = this.forecastFacade.incomeDefinitions();
    return query.trim() ? definitions.filter((d) => matches(query, d.description)) : definitions;
  });

  private readonly previewSize = 8;
  readonly showAllUpcoming = signal(false);

  readonly upcomingRows = computed(() =>
    this.activeTab() === 'expenses'
      ? this.forecastFacade.upcomingExpenses()
      : this.forecastFacade.upcomingIncomes(),
  );
  readonly visibleUpcomingRows = computed(() =>
    this.showAllUpcoming() ? this.upcomingRows() : this.upcomingRows().slice(0, this.previewSize),
  );
  readonly upcomingTotal = computed(() =>
    this.upcomingRows().reduce((total, row) => total + Number(row.amount ?? 0), 0),
  );

  readonly showSkeleton = computed(
    () => this.forecastFacade.isLoading() && !this.forecastFacade.hasLoaded(),
  );

  setActiveTab(tab: ForecastPageTab): void {
    this.activeTab.set(tab);
    this.showAllUpcoming.set(false);
  }

  onTabKeydown(event: KeyboardEvent): void {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
    event.preventDefault();
    const step = event.key === 'ArrowRight' ? 1 : tabs.length - 1;
    const next = tabs[(tabs.indexOf(this.activeTab()) + step) % tabs.length];
    this.setActiveTab(next);
    document.getElementById(`tab-forecast-${next}`)?.focus();
  }

  onWindowChanged(days: string | number): void {
    this.forecastFacade.setUpcomingWindow(Number(days));
    this.showAllUpcoming.set(false);
  }

  editExpense(definition: ForecastExpenseDefinition): void {
    this.forecastFacade.startExpenseEdit(definition);
    this.focusField('forecast-expense-description');
  }

  editIncome(definition: ForecastIncomeDefinition): void {
    this.forecastFacade.startIncomeEdit(definition);
    this.focusField('forecast-income-description');
  }

  periodLabel(start: string, end: string | null | undefined, isOneTime: boolean): string {
    const format = (value: string) =>
      new Intl.DateTimeFormat(this.i18n.locale, {
        day: 'numeric',
        month: 'short',
        year: 'numeric',
      }).format(new Date(`${value.slice(0, 10)}T00:00:00`));
    if (isOneTime) return this.i18n.t('forecasts.periodOn', { date: format(start) });
    return end
      ? this.i18n.t('forecasts.periodRange', { start: format(start), end: format(end) })
      : this.i18n.t('forecasts.periodFrom', { date: format(start) });
  }

  isOneTime(typeId: string): boolean {
    return this.forecastFacade.isOneTimeRecurrenceType(typeId);
  }

  private focusField(id: string): void {
    setTimeout(() => {
      const element = document.getElementById(id) as HTMLInputElement | null;
      if (!element) return;
      element.closest('form')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      element.focus({ preventScroll: true });
    });
  }
}
