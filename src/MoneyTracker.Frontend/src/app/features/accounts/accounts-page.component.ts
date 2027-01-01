import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MonthNavigatorComponent } from '../../shared/components/month-navigator.component';
import { TranslatePipe, TranslatePluralPipe } from '../../i18n/translate.pipe';
import { Account, AccountTypeCode, HorizonPreset, InvestmentValuation } from './account.models';
import { ReceivableFacadeService } from '../receivables/receivable-facade.service';
import { AccountFacadeService, accountTypeLabelKey } from './account-facade.service';
import { BalanceProjectionCardComponent } from './balance-projection-card.component';
import { ProjectionBenchmarkFacadeService } from './projection-benchmark-facade.service';

const currentMonth = () => {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
};

interface AccountGroup {
  code: AccountTypeCode;
  accounts: Account[];
  total: number;
}

@Component({
  selector: 'app-accounts-page',
  templateUrl: './accounts-page.component.html',
  standalone: true,
  imports: [
    CurrencyPipe,
    DatePipe,
    FormsModule,
    RouterLink,
    MonthNavigatorComponent,
    TranslatePipe,
    TranslatePluralPipe,
    BalanceProjectionCardComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountsPageComponent {
  readonly facade = inject(AccountFacadeService);
  readonly receivables = inject(ReceivableFacadeService);
  readonly benchmarks = inject(ProjectionBenchmarkFacadeService);
  readonly typeLabel = accountTypeLabelKey;
  readonly month = signal(currentMonth());
  readonly horizonPresets: HorizonPreset[] = [
    'yearEnd',
    'months6',
    'months12',
    'nextYearEnd',
    'custom',
  ];
  readonly horizonLabelKey = (preset: HorizonPreset) => `projection.horizon.${preset}` as const;

  readonly groups = computed<AccountGroup[]>(() =>
    this.facade
      .types()
      .map((type) => {
        const accounts = this.facade.accounts().filter((a) => a.accountTypeId === type.id);
        return {
          code: type.code,
          accounts,
          total: accounts.reduce((total, a) => total + Number(a.balance), 0),
        };
      })
      .filter((group) => group.accounts.length > 0),
  );

  readonly staleIds = computed(() => new Set(this.facade.staleAccounts().map((a) => a.id)));

  constructor() {
    void this.facade.load();
    void this.receivables.load();
    void this.facade.loadProjection(this.month());
    void this.facade.loadHorizonProjection();
    void this.benchmarks.load();
  }

  onMonthChange(month: string): void {
    this.month.set(month);
    void this.facade.loadProjection(month);
  }

  onTypeChange(accountTypeId: string): void {
    this.facade.applyTypeDefaults(accountTypeId);
  }

  onHorizonPresetChange(preset: HorizonPreset): void {
    this.facade.setHorizon({ preset });
  }

  onCustomHorizonChange(date: string): void {
    if (date) this.facade.setHorizon({ preset: 'custom', customDate: date });
  }

  setValuation(valuation: InvestmentValuation): void {
    this.facade.setValuation(valuation);
  }

  edit(account: Account, balanceOnly = false): void {
    if (balanceOnly) this.facade.startBalanceUpdate(account);
    else this.facade.startEdit(account);
    setTimeout(() => {
      const element = document.getElementById(
        balanceOnly ? 'account-balance' : 'account-name',
      ) as HTMLInputElement | null;
      element?.closest('form')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      element?.focus({ preventScroll: true });
      if (balanceOnly) element?.select();
    });
  }
}
