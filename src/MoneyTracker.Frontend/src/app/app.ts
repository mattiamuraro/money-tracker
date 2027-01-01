import { Component, OnInit, ChangeDetectionStrategy, signal } from '@angular/core';
import { NavigationEnd, Router, RouterModule } from '@angular/router';
import { CommonModule } from '@angular/common';
import { filter } from 'rxjs/operators';
import { AuthService } from './auth/auth.service';
import { ConfirmationDialogComponent } from './shared/components/confirmation-dialog.component';
import { ToastHostComponent } from './shared/components/toast-host.component';
import { NotificationService } from './shared/services/notification.service';
import { getApiErrorMessage, isUnauthorizedError } from './shared/utils/api-error';
import { PaymentFacadeService } from './features/payments/payment-facade.service';
import { IncomeFacadeService } from './features/incomes/income-facade.service';
import { ForecastFacadeService } from './features/forecasts/forecast-facade.service';
import { BudgetFacadeService } from './features/forecasts/budgets/budget-facade.service';
import { I18nService } from './i18n/i18n.service';
import { TranslatePipe } from './i18n/translate.pipe';
import { LanguageSwitcherComponent } from './i18n/language-switcher.component';

@Component({
  selector: 'app-root',
  templateUrl: './app.html',
  standalone: true,
  styleUrl: './app.css',
  imports: [
    CommonModule,
    RouterModule,
    ConfirmationDialogComponent,
    ToastHostComponent,
    TranslatePipe,
    LanguageSwitcherComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App implements OnInit {
  public readonly isLoginRoute = signal(false);
  public theme = signal<'light' | 'dark'>('dark');
  public isLoading = signal(false);

  private readonly themeStorageKey = 'money-tracker.theme';

  constructor(
    private readonly authService: AuthService,
    private readonly router: Router,
    private readonly notifications: NotificationService,
    private readonly i18n: I18nService,
    public readonly paymentFacade: PaymentFacadeService,
    public readonly incomeFacade: IncomeFacadeService,
    public readonly forecastFacade: ForecastFacadeService,
    private readonly budgetFacade: BudgetFacadeService,
  ) {}

  async ngOnInit(): Promise<void> {
    this.initializeTheme();
    this.isLoginRoute.set(this.router.url.startsWith('/login'));

    this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd))
      .subscribe((e: NavigationEnd) => {
        this.isLoginRoute.set(e.urlAfterRedirects.startsWith('/login'));

        if (!this.isLoginRoute()) {
          void this.loadDataForRoute(e.urlAfterRedirects);
        }
      });

    // Before the initial navigation router.url is still '/': loading now would call the APIs
    // before the guard had a chance to redirect to /login. The first NavigationEnd loads the data.
    if (this.router.navigated && !this.isLoginRoute()) {
      await this.loadDataForRoute(this.router.url);
    }
  }

  public get isDarkTheme(): boolean {
    return this.theme() === 'dark';
  }

  public toggleTheme(): void {
    this.setTheme(this.isDarkTheme ? 'light' : 'dark', true);
  }

  public async reloadDashboard(): Promise<void> {
    await this.loadDataForRoute(this.router.url, true);
  }

  public logout(): void {
    this.authService.logout();
  }

  private async loadDataForRoute(url: string, force = false): Promise<void> {
    this.isLoading.set(true);
    try {
      const results = await Promise.allSettled(this.getLoadersForRoute(url, force));
      const failure = results.find(
        (result): result is PromiseRejectedResult =>
          result.status === 'rejected' && !isUnauthorizedError(result.reason),
      );

      if (failure) {
        this.notifications.error(
          getApiErrorMessage(failure.reason, this.i18n.t('errors.loadFailed')),
        );
      } else if (force) {
        this.notifications.info(this.i18n.t('info.refreshed'), 2000);
      }
    } finally {
      this.isLoading.set(false);
    }
  }

  private getLoadersForRoute(url: string, force: boolean): Promise<unknown>[] {
    // Budgets: their remaining part is expected spending in the month totals.
    if (url.startsWith('/transactions')) {
      return [
        this.paymentFacade.loadAll(force),
        this.incomeFacade.loadAll(),
        this.budgetFacade.load(),
      ];
    }

    if (url.startsWith('/forecasts')) {
      return [this.forecastFacade.loadAll(force), this.paymentFacade.loadCategoriesOnly(force)];
    }

    if (url.startsWith('/categories')) {
      return [this.paymentFacade.loadCategoriesOnly(force)];
    }

    return [
      this.paymentFacade.loadAll(force),
      this.incomeFacade.loadAll(),
      this.budgetFacade.load(),
    ];
  }

  private initializeTheme(): void {
    const preferredTheme = this.getPreferredTheme();
    this.setTheme(preferredTheme, false);
  }

  private getPreferredTheme(): 'light' | 'dark' {
    try {
      const stored = localStorage.getItem(this.themeStorageKey);
      if (stored === 'light' || stored === 'dark') {
        return stored;
      }
    } catch {
      // ignore
    }
    return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  }

  private setTheme(theme: 'light' | 'dark', persist: boolean): void {
    this.theme.set(theme);
    document.documentElement.setAttribute('data-theme', theme);
    if (persist) {
      try {
        localStorage.setItem(this.themeStorageKey, theme);
      } catch {
        // ignore
      }
    }
  }
}
