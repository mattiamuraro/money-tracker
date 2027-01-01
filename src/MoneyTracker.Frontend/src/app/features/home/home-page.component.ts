import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { MonthNavigatorComponent } from '../../shared/components/month-navigator.component';
import { TranslatePipe, TranslatePluralPipe } from '../../i18n/translate.pipe';
import { AccountFacadeService } from '../accounts/account-facade.service';
import { BalanceProjectionCardComponent } from '../accounts/balance-projection-card.component';
import { ForecastFacadeService } from '../forecasts/forecast-facade.service';
import { IncomeFacadeService } from '../incomes/income-facade.service';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import { MonthOverviewService, PendingItem } from './month-overview.service';

type UpcomingScope = 'next7' | 'month';

const dateInput = (offsetDays: number) => {
  const now = new Date();
  const date = new Date(now.getFullYear(), now.getMonth(), now.getDate() + offsetDays);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
};

@Component({
  selector: 'app-home-page',
  templateUrl: './home-page.component.html',
  standalone: true,
  imports: [
    CurrencyPipe,
    DatePipe,
    RouterLink,
    MonthNavigatorComponent,
    TranslatePipe,
    TranslatePluralPipe,
    BalanceProjectionCardComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomePageComponent {
  readonly overview = inject(MonthOverviewService);
  readonly paymentFacade = inject(PaymentFacadeService);
  private readonly incomeFacade = inject(IncomeFacadeService);
  private readonly forecastFacade = inject(ForecastFacadeService);
  readonly accounts = inject(AccountFacadeService);
  private readonly router = inject(Router);

  private readonly pendingPreviewSize = 6;
  readonly showAllPending = signal(false);
  readonly upcomingScope = signal<UpcomingScope>('next7');

  readonly today = dateInput(0);
  readonly tomorrow = dateInput(1);

  constructor() {
    // Recording, discarding or refreshing changes the month lists: keep the 7-day view in sync.
    effect(() => {
      this.paymentFacade.paymentOccurrences();
      this.incomeFacade.incomeOccurrences();
      untracked(() => void this.overview.loadUpcoming());
    });

    // The cash projection depends on the month and on every recorded or pending movement.
    effect(() => {
      const month = this.overview.month();
      this.paymentFacade.payments();
      this.paymentFacade.paymentOccurrences();
      this.incomeFacade.incomes();
      this.incomeFacade.incomeOccurrences();
      if (month) untracked(() => void this.accounts.loadProjection(month));
    });
  }

  readonly scopedPendingItems = computed(() =>
    this.upcomingScope() === 'next7' ? this.overview.upcomingItems() : this.overview.pendingItems(),
  );

  readonly visiblePendingItems = computed(() => {
    const items = this.scopedPendingItems();
    return this.showAllPending() ? items : items.slice(0, this.pendingPreviewSize);
  });

  readonly hiddenPendingCount = computed(() =>
    Math.max(0, this.scopedPendingItems().length - this.visiblePendingItems().length),
  );

  readonly showSkeleton = computed(() => this.overview.isLoading() && !this.overview.hasLoaded());
  readonly needsFirstCategory = computed(
    () => this.overview.hasLoaded() && !this.paymentFacade.hasCategories(),
  );

  readonly topCategories = computed(() => this.overview.categorySpend().slice(0, 6));

  setUpcomingScope(scope: UpcomingScope): void {
    this.upcomingScope.set(scope);
    this.showAllPending.set(false);
  }

  /** Opens the transactions page with the form prefilled from the forecast. */
  record(item: PendingItem): void {
    const occurrence = item.occurrence;
    this.overview.setMonth(occurrence.expectedDate.slice(0, 7));
    if (item.isIncome) {
      this.incomeFacade.startIncomeFromOccurrence(occurrence);
    } else {
      this.paymentFacade.startPaymentFromOccurrence(occurrence);
    }
    void this.router.navigate(['/transactions'], {
      queryParams: item.isIncome ? { tab: 'incomes' } : {},
    });
  }

  discard(item: PendingItem): void {
    void this.forecastFacade.discardForecastOccurrence(item.occurrence, item.isIncome);
  }
}
