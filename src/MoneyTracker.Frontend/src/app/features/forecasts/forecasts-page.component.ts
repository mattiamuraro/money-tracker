import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../i18n/i18n.service';
import { TranslatePipe } from '../../i18n/translate.pipe';
import { TranslationKey } from '../../i18n/translations/en';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import { ForecastFacadeService } from './forecast-facade.service';
import { ForecastExpenseDefinition, ForecastIncomeDefinition } from './forecast.models';

type ForecastPageTab = 'expenses' | 'incomes';

@Component({
  selector: 'app-forecasts-page',
  templateUrl: './forecasts-page.component.html',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForecastsPageComponent {
  readonly forecastFacade = inject(ForecastFacadeService);
  readonly paymentFacade = inject(PaymentFacadeService);
  private readonly i18n = inject(I18nService);

  readonly activeTab = signal<ForecastPageTab>('expenses');
  readonly windowOptions: { days: number; label: TranslationKey }[] = [
    { days: 30, label: 'forecasts.window30' },
    { days: 90, label: 'forecasts.window90' },
    { days: 365, label: 'forecasts.window365' },
  ];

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
    const next: ForecastPageTab = this.activeTab() === 'expenses' ? 'incomes' : 'expenses';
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
