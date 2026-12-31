import { Injectable, computed, inject, signal } from '@angular/core';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { I18nService } from '../../i18n/i18n.service';
import { TranslationKey } from '../../i18n/translations/en';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { NotificationService } from '../../shared/services/notification.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { ReceivableFacadeService } from '../receivables/receivable-facade.service';
import {
  Account,
  AccountFormModel,
  AccountType,
  AccountTypeCode,
  BalanceProjection,
  HorizonPreset,
  InvestmentValuation,
  ProjectionHorizon,
} from './account.models';

const VALUATION_STORAGE_KEY = 'mt.investmentValuation';
const HORIZON_STORAGE_KEY = 'mt.projectionHorizon';
const HORIZON_PRESETS: HorizonPreset[] = [
  'yearEnd',
  'months6',
  'months12',
  'nextYearEnd',
  'custom',
];
/** Balances older than this are flagged as worth updating. */
export const STALE_BALANCE_DAYS = 30;

const todayInput = () => {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
};

const toDateInput = (date: Date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;

/** End date of a horizon preset, relative to today. */
export const horizonEndDate = (horizon: ProjectionHorizon, today = new Date()): string => {
  const year = today.getFullYear();
  const month = today.getMonth();
  switch (horizon.preset) {
    case 'months6':
      return toDateInput(new Date(year, month + 7, 0));
    case 'months12':
      return toDateInput(new Date(year, month + 13, 0));
    case 'nextYearEnd':
      return toDateInput(new Date(year + 1, 11, 31));
    case 'custom':
      return horizon.customDate || toDateInput(new Date(year, 11, 31));
    default:
      return toDateInput(new Date(year, 11, 31));
  }
};

const sum = (values: number[]) => values.reduce((total, value) => total + value, 0);

export const accountTypeLabelKey = (code: AccountTypeCode | string): TranslationKey =>
  `accounts.type.${code}` as TranslationKey;

/**
 * Net worth section: account balances (checking accounts, credit cards, cash, investments),
 * open receivables, totals and the end-of-month cash projection that starts from those balances.
 */
@Injectable({ providedIn: 'root' })
export class AccountFacadeService {
  private readonly api = inject(MoneyTrackerApiService);
  private readonly i18n = inject(I18nService);
  private readonly notifications = inject(NotificationService);
  private readonly confirmation = inject(ConfirmationDialogService);
  private readonly receivableFacade = inject(ReceivableFacadeService);

  readonly accounts = signal<Account[]>([]);
  readonly types = signal<AccountType[]>([]);
  readonly isLoading = signal(false);
  readonly hasLoaded = signal(false);
  readonly loadError = signal<string | null>(null);

  readonly form = signal<AccountFormModel>(this.emptyForm());
  readonly editingId = signal<string | null>(null);
  readonly isSaving = signal(false);
  readonly isEditing = computed(() => this.editingId() !== null);

  readonly valuation = signal<InvestmentValuation>(this.readValuation());

  readonly projection = signal<BalanceProjection | null>(null);
  readonly projectionMonth = signal<string | null>(null);
  readonly projectionLoading = signal(false);
  readonly projectionError = signal<string | null>(null);
  private projectionRequest = 0;

  /** Second projection, at a selectable horizon (end of year by default). */
  readonly horizon = signal<ProjectionHorizon>(this.readHorizon());
  readonly horizonDate = computed(() => horizonEndDate(this.horizon()));
  readonly horizonProjection = signal<BalanceProjection | null>(null);
  readonly horizonLoading = signal(false);
  readonly horizonError = signal<string | null>(null);
  private horizonRequest = 0;
  private horizonActive = false;

  readonly selectedType = computed(() =>
    this.types().find((type) => type.id === this.form().accountTypeId),
  );

  private readonly byCode = (codes: AccountTypeCode[]) =>
    computed(() => this.accounts().filter((a) => codes.includes(a.accountTypeCode)));

  readonly liquidAccounts = this.byCode(['CHK', 'CASH']);
  readonly cardAccounts = this.byCode(['CARD']);
  readonly investmentAccounts = this.byCode(['INV']);

  readonly liquidity = computed(() => sum(this.liquidAccounts().map((a) => Number(a.balance))));
  readonly cardDebt = computed(() => sum(this.cardAccounts().map((a) => Number(a.balance))));
  /** Open receivables, managed in their own section. */
  readonly receivables = computed(() => this.receivableFacade.openTotal());
  readonly investedTotal = computed(() =>
    sum(this.investmentAccounts().map((a) => Number(a.investedAmount ?? a.balance))),
  );
  readonly marketTotal = computed(() =>
    sum(this.investmentAccounts().map((a) => Number(a.balance))),
  );
  readonly investments = computed(() =>
    this.valuation() === 'invested' ? this.investedTotal() : this.marketTotal(),
  );
  readonly investmentGain = computed(() => this.marketTotal() - this.investedTotal());
  readonly netWorth = computed(
    () => this.liquidity() - this.cardDebt() + this.receivables() + this.investments(),
  );

  readonly staleAccounts = computed(() => {
    const limit = new Date();
    limit.setDate(limit.getDate() - STALE_BALANCE_DAYS);
    const limitInput = `${limit.getFullYear()}-${String(limit.getMonth() + 1).padStart(2, '0')}-${String(limit.getDate()).padStart(2, '0')}`;
    return this.accounts().filter((a) => a.balanceDate.slice(0, 10) < limitInput);
  });

  async load(): Promise<void> {
    this.isLoading.set(true);
    try {
      const [types, accounts] = await Promise.all([
        this.types().length ? Promise.resolve(this.types()) : this.api.getAccountTypes(),
        this.api.getAccounts(),
      ]);
      this.types.set(types);
      this.accounts.set(accounts);
      this.loadError.set(null);
      if (!this.form().accountTypeId && types.length) this.applyTypeDefaults(types[0].id);
    } catch (error) {
      this.loadError.set(getApiErrorMessage(error, this.i18n.t('accounts.loadFailed')));
    } finally {
      this.isLoading.set(false);
      this.hasLoaded.set(true);
    }
  }

  /** Loads the projected balance at the end of `month` (`YYYY-MM`); stale responses are dropped. */
  async loadProjection(month: string): Promise<void> {
    const request = ++this.projectionRequest;
    this.projectionMonth.set(month);
    this.projectionLoading.set(true);
    try {
      const projection = await this.api.getBalanceProjection(month, this.valuation());
      if (request !== this.projectionRequest) return;
      this.projection.set(projection);
      this.projectionError.set(null);
    } catch (error) {
      if (request !== this.projectionRequest) return;
      this.projectionError.set(getApiErrorMessage(error, this.i18n.t('accounts.projectionFailed')));
    } finally {
      if (request === this.projectionRequest) this.projectionLoading.set(false);
    }
  }

  /** Loads the projection at the selected horizon; stale responses are dropped. */
  async loadHorizonProjection(): Promise<void> {
    const request = ++this.horizonRequest;
    this.horizonActive = true;
    this.horizonLoading.set(true);
    try {
      const projection = await this.api.getBalanceProjectionAt(
        this.horizonDate(),
        this.valuation(),
      );
      if (request !== this.horizonRequest) return;
      this.horizonProjection.set(projection);
      this.horizonError.set(null);
    } catch (error) {
      if (request !== this.horizonRequest) return;
      this.horizonError.set(getApiErrorMessage(error, this.i18n.t('accounts.projectionFailed')));
    } finally {
      if (request === this.horizonRequest) this.horizonLoading.set(false);
    }
  }

  setHorizon(patch: Partial<ProjectionHorizon>): void {
    const next = { ...this.horizon(), ...patch };
    if (next.preset === 'custom' && !next.customDate) next.customDate = this.horizonDate();
    this.horizon.set(next);
    try {
      localStorage.setItem(HORIZON_STORAGE_KEY, JSON.stringify(next));
    } catch {
      // Storage unavailable: the choice lasts for the session.
    }
    void this.loadHorizonProjection();
  }

  /** Applies to the net worth and to the projections, which are reloaded. */
  setValuation(valuation: InvestmentValuation): void {
    if (valuation === this.valuation()) return;
    this.valuation.set(valuation);
    try {
      localStorage.setItem(VALUATION_STORAGE_KEY, valuation);
    } catch {
      // Storage unavailable (private mode): the choice lasts for the session.
    }
    const month = this.projectionMonth();
    if (month) void this.loadProjection(month);
    if (this.horizonActive) void this.loadHorizonProjection();
  }

  updateForm(patch: Partial<AccountFormModel>): void {
    this.form.update((current) => ({ ...current, ...patch }));
  }

  /** Changing type resets the fields that depend on it to sensible defaults. */
  applyTypeDefaults(accountTypeId: string): void {
    const type = this.types().find((t) => t.id === accountTypeId);
    this.updateForm({
      accountTypeId,
      investedAmount: type?.isInvestment ? this.form().investedAmount : null,
    });
  }

  startEdit(account: Account): void {
    this.editingId.set(account.id);
    this.form.set({
      name: account.name,
      accountTypeId: account.accountTypeId,
      balance: Number(account.balance),
      investedAmount: account.investedAmount ?? null,
      balanceDate: account.balanceDate.slice(0, 10),
    });
  }

  /** Quick balance update: same account, new balance as of today. */
  startBalanceUpdate(account: Account): void {
    this.startEdit(account);
    this.updateForm({ balanceDate: todayInput() });
  }

  cancelEdit(): void {
    this.resetForm();
  }

  resetForm(): void {
    const typeId = this.form().accountTypeId || this.types()[0]?.id || '';
    this.editingId.set(null);
    this.form.set(this.emptyForm());
    if (typeId) this.applyTypeDefaults(typeId);
  }

  async submit(): Promise<void> {
    if (this.isSaving()) return;
    const id = this.editingId();
    this.isSaving.set(true);
    try {
      if (id) {
        await this.api.updateAccount(id, this.form());
      } else {
        await this.api.createAccount(this.form());
      }
      this.notifications.success(this.i18n.t(id ? 'accounts.updated' : 'accounts.created'));
      this.resetForm();
      await this.refresh();
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('accounts.saveFailed')));
    } finally {
      this.isSaving.set(false);
    }
  }

  async delete(account: Account): Promise<void> {
    const confirmed = await this.confirmation.show({
      title: this.i18n.t('accounts.deleteTitle'),
      message: this.i18n.t('accounts.deleteMessage', { name: account.name }),
      confirmButtonText: this.i18n.t('common.delete'),
      isDangerous: true,
    });
    if (!confirmed) return;

    try {
      await this.api.deleteAccount(account.id);
      if (this.editingId() === account.id) this.resetForm();
      await this.refresh();
      this.notifications.success(this.i18n.t('accounts.deleted'), undefined, {
        label: this.i18n.t('common.undo'),
        run: () => this.restore(account),
      });
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('accounts.deleteFailed')));
    }
  }

  async restore(account: Account): Promise<void> {
    try {
      await this.api.restoreAccount(account.id);
      await this.refresh();
      this.notifications.success(this.i18n.t('accounts.restored'));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('accounts.restoreFailed')));
    }
  }

  /** Reloads the balances and the projections currently shown. */
  private async refresh(): Promise<void> {
    const month = this.projectionMonth();
    await Promise.all([
      this.load(),
      month ? this.loadProjection(month) : Promise.resolve(),
      this.horizonActive ? this.loadHorizonProjection() : Promise.resolve(),
    ]);
  }

  private emptyForm(): AccountFormModel {
    return {
      name: '',
      accountTypeId: '',
      balance: null,
      investedAmount: null,
      balanceDate: todayInput(),
    };
  }

  private readHorizon(): ProjectionHorizon {
    const fallback: ProjectionHorizon = { preset: 'yearEnd', customDate: '' };
    try {
      const stored = JSON.parse(localStorage.getItem(HORIZON_STORAGE_KEY) ?? 'null');
      if (!stored || !HORIZON_PRESETS.includes(stored.preset)) return fallback;
      const customDate = /^\d{4}-\d{2}-\d{2}$/.test(stored.customDate ?? '')
        ? stored.customDate
        : '';
      return { preset: stored.preset, customDate };
    } catch {
      return fallback;
    }
  }

  private readValuation(): InvestmentValuation {
    try {
      return localStorage.getItem(VALUATION_STORAGE_KEY) === 'invested' ? 'invested' : 'market';
    } catch {
      return 'market';
    }
  }
}
