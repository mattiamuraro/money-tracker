import { Injectable, computed, inject, signal } from '@angular/core';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { I18nService } from '../../i18n/i18n.service';
import { NotificationService } from '../../shared/services/notification.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { PaymentCategory } from '../payments/payment.models';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import {
  AmazonAssignment,
  AmazonCardPayment,
  AmazonCharge,
  AmazonImportResult,
  AmazonPair,
  AmazonPairingRow,
  AmazonReconciliation,
  AmazonWizardStep,
  parseAmazonExport,
} from './amazon.models';

const dayNumber = (date: string) => Date.parse(`${date}T00:00:00Z`) / 86_400_000;
const sameAmount = (a: number, b: number) => Math.round(a * 100) === Math.round(b * 100);

/**
 * Amazon reconciliation wizard.
 * 1. Import: the JSON exported by the bookmarklet is stored (charges already imported are skipped).
 * 2. Pair: the card payments with "Amazon" in the description are paired with the Amazon charges.
 *    The server proposes the pairs (same amount, close dates); the user fixes, adds or removes them.
 *    Payments without a charge stay empty, charges without a payment can be ignored or left for later.
 * 3. Categories: the user confirms the category of every payment (suggested from past choices for
 *    the same products) and saves everything at once, with undo.
 */
@Injectable({ providedIn: 'root' })
export class AmazonFacadeService {
  private readonly api = inject(MoneyTrackerApiService);
  private readonly i18n = inject(I18nService);
  private readonly notifications = inject(NotificationService);
  private readonly paymentFacade = inject(PaymentFacadeService);

  readonly step = signal<AmazonWizardStep>(1);
  readonly isLoading = signal(false);
  readonly hasLoaded = signal(false);
  readonly loadError = signal<string | null>(null);

  // ── Step 1: import ──
  readonly pasteText = signal('');
  readonly pasteError = signal<string | null>(null);
  readonly isImporting = signal(false);
  readonly importResult = signal<AmazonImportResult | null>(null);

  // ── Data ──
  readonly charges = signal<AmazonCharge[]>([]);
  readonly payments = signal<AmazonCardPayment[]>([]);
  readonly categories = signal<PaymentCategory[]>([]);

  // ── Step 2: pairs (payment id → charge) and ignored charges ──
  readonly pairs = signal<ReadonlyMap<string, AmazonPair>>(new Map());
  readonly ignored = signal<ReadonlySet<string>>(new Set());

  // ── Step 3: chosen categories (payment id → category id; missing = keep the current one) ──
  readonly chosenCategories = signal<ReadonlyMap<string, string>>(new Map());
  readonly updateDescriptions = signal(true);
  readonly isSaving = signal(false);

  readonly chargeById = computed(() => new Map(this.charges().map((c) => [c.id, c])));
  readonly categoryNames = computed(() => new Map(this.categories().map((c) => [c.id, c.name])));
  readonly pendingCount = computed(() => this.charges().length);

  /** Charges paired with some payment. */
  private readonly pairedChargeIds = computed(
    () => new Set([...this.pairs().values()].map((p) => p.chargeId)),
  );

  readonly rows = computed<AmazonPairingRow[]>(() => {
    const pairs = this.pairs();
    const charges = this.chargeById();
    return this.payments().map((payment) => {
      const pair = pairs.get(payment.id);
      const charge = pair ? (charges.get(pair.chargeId) ?? null) : null;
      return {
        payment,
        charge,
        kind: charge ? pair!.kind : null,
        amountDiffers: !!charge && !sameAmount(charge.amount, payment.amount),
      };
    });
  });

  /** Charges with no payment yet and not ignored: the "to place" tray. */
  readonly unpairedCharges = computed(() => {
    const paired = this.pairedChargeIds();
    const ignored = this.ignored();
    return this.charges().filter((c) => !paired.has(c.id) && !ignored.has(c.id));
  });

  readonly ignoredCharges = computed(() => {
    const ignored = this.ignored();
    return this.charges().filter((c) => ignored.has(c.id));
  });

  readonly unpairedPayments = computed(() => this.rows().filter((r) => !r.charge));

  readonly summary = computed(() => {
    const rows = this.rows();
    return {
      paired: rows.filter((r) => !!r.charge).length,
      toCheck: rows.filter((r) => r.kind === 'uncertain' || r.amountDiffers).length,
      paymentsWithoutCharge: rows.filter((r) => !r.charge).length,
      chargesWithoutPayment: this.unpairedCharges().length,
      ignored: this.ignored().size,
    };
  });

  /** What will be saved: only payments that get a charge or a different category. */
  readonly assignments = computed<AmazonAssignment[]>(() => {
    const chosen = this.chosenCategories();
    return this.rows()
      .map((row) => {
        const categoryId = chosen.get(row.payment.id) ?? null;
        return {
          paymentId: row.payment.id,
          chargeId: row.charge?.id ?? null,
          categoryId:
            categoryId && categoryId !== row.payment.paymentCategoryId ? categoryId : null,
        };
      })
      .filter((a) => a.chargeId !== null || a.categoryId !== null);
  });

  readonly canSave = computed(
    () => !this.isSaving() && (this.assignments().length > 0 || this.ignored().size > 0),
  );

  /** Loads once (the transactions page loads early to show the pending count on the tab). */
  async ensureLoaded(): Promise<void> {
    if (!this.hasLoaded() && !this.isLoading()) await this.load();
  }

  async load(): Promise<void> {
    this.isLoading.set(true);
    try {
      const [reconciliation, categories] = await Promise.all([
        this.api.getAmazonReconciliation(),
        this.api.getCategories(),
      ]);
      this.categories.set([...categories].sort((a, b) => a.name.localeCompare(b.name)));
      this.reset(reconciliation);
      this.loadError.set(null);
    } catch (error) {
      this.loadError.set(getApiErrorMessage(error, this.i18n.t('amazon.loadFailed')));
    } finally {
      this.isLoading.set(false);
      this.hasLoaded.set(true);
    }
  }

  // ── Step 1 ──

  /** Imports pasted or uploaded text; returns whether it worked. */
  async importText(text: string): Promise<boolean> {
    this.pasteText.set(text);
    const data = parseAmazonExport(text);
    if (!data) {
      this.pasteError.set(this.i18n.t('amazon.pasteInvalid'));
      return false;
    }
    if (data.charges.length === 0) {
      this.pasteError.set(this.i18n.t('amazon.pasteEmpty'));
      return false;
    }

    this.pasteError.set(null);
    this.isImporting.set(true);
    try {
      const result = await this.api.importAmazonExport(data);
      this.importResult.set(result);
      this.pasteText.set('');
      await this.load();
      return true;
    } catch (error) {
      this.pasteError.set(getApiErrorMessage(error, this.i18n.t('amazon.importFailed')));
      return false;
    } finally {
      this.isImporting.set(false);
    }
  }

  goTo(step: AmazonWizardStep): void {
    if (step > 1 && this.pendingCount() === 0 && this.payments().length === 0) return;
    this.step.set(step);
  }

  // ── Step 2 ──

  /**
   * Pairs a payment with a charge (null removes the pair). A charge already paired elsewhere moves
   * here. A suggested category fills the payment's category if the user has not chosen one.
   */
  pair(paymentId: string, chargeId: string | null): void {
    const current = this.pairs();
    const next = new Map(current);
    const removed: [string, string][] = [];
    for (const [otherPayment, pair] of current) {
      if (otherPayment === paymentId || pair.chargeId === chargeId) {
        next.delete(otherPayment);
        removed.push([otherPayment, pair.chargeId]);
      }
    }
    if (chargeId) next.set(paymentId, { chargeId, kind: 'manual' });
    this.pairs.set(next);

    // A suggestion that came with a charge leaves with it.
    for (const [payment, charge] of removed) {
      const suggested = this.chargeById().get(charge)?.suggestedCategoryId;
      if (suggested && this.categoryFor(payment) === suggested) this.setCategory(payment, '');
    }
    if (chargeId) {
      this.unignore(chargeId);
      this.applySuggestion(paymentId, chargeId);
    }
  }

  /** Accepts an uncertain automatic pair as it is. */
  confirmPair(paymentId: string): void {
    this.pairs.update((current) => {
      const pair = current.get(paymentId);
      if (!pair) return current;
      const next = new Map(current);
      next.set(paymentId, { ...pair, kind: 'manual' });
      return next;
    });
  }

  ignore(chargeId: string): void {
    this.ignored.update((current) => new Set(current).add(chargeId));
  }

  unignore(chargeId: string): void {
    if (!this.ignored().has(chargeId)) return;
    this.ignored.update((current) => {
      const next = new Set(current);
      next.delete(chargeId);
      return next;
    });
  }

  /**
   * Charges that can go with a payment, best first: the one paired now, then same amount, then
   * closest amount and closest date. Ignored charges are left out.
   */
  candidatesFor(payment: AmazonCardPayment): AmazonCharge[] {
    const current = this.pairs().get(payment.id)?.chargeId;
    const paired = this.pairedChargeIds();
    const ignored = this.ignored();
    return this.charges()
      .filter((c) => c.id === current || (!paired.has(c.id) && !ignored.has(c.id)))
      .sort(
        (a, b) =>
          Number(b.id === current) - Number(a.id === current) ||
          Math.abs(a.amount - payment.amount) - Math.abs(b.amount - payment.amount) ||
          Math.abs(dayNumber(a.chargeDate) - dayNumber(payment.date)) -
            Math.abs(dayNumber(b.chargeDate) - dayNumber(payment.date)),
      );
  }

  /** Payments a tray charge can go to: those without a charge, closest amount and date first. */
  paymentsFor(charge: AmazonCharge): AmazonCardPayment[] {
    return this.unpairedPayments()
      .map((r) => r.payment)
      .sort(
        (a, b) =>
          Math.abs(a.amount - charge.amount) - Math.abs(b.amount - charge.amount) ||
          Math.abs(dayNumber(a.date) - dayNumber(charge.chargeDate)) -
            Math.abs(dayNumber(b.date) - dayNumber(charge.chargeDate)),
      );
  }

  isExactCandidate(charge: AmazonCharge, payment: AmazonCardPayment): boolean {
    return sameAmount(charge.amount, payment.amount);
  }

  // ── Step 3 ──

  categoryFor(paymentId: string): string {
    return this.chosenCategories().get(paymentId) ?? '';
  }

  isSuggested(row: AmazonPairingRow): boolean {
    const suggested = row.charge?.suggestedCategoryId;
    return !!suggested && this.categoryFor(row.payment.id) === suggested;
  }

  setCategory(paymentId: string, categoryId: string): void {
    this.chosenCategories.update((current) => {
      const next = new Map(current);
      if (categoryId) next.set(paymentId, categoryId);
      else next.delete(paymentId);
      return next;
    });
  }

  async save(): Promise<void> {
    if (!this.canSave()) return;
    this.isSaving.set(true);
    try {
      const result = await this.api.applyAmazonReconciliation({
        assignments: this.assignments(),
        ignoredChargeIds: [...this.ignored()],
        updateDescriptions: this.updateDescriptions(),
      });
      this.importResult.set(null);
      await this.load();
      void this.paymentFacade.loadAll();
      this.step.set(1);
      this.notifications.success(
        this.i18n.t('amazon.saved', {
          linked: result.linked,
          categories: result.categoriesChanged,
          ignored: result.ignored,
        }),
        undefined,
        { label: this.i18n.t('common.undo'), run: () => this.undo(result.undo) },
      );
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('amazon.saveFailed')));
    } finally {
      this.isSaving.set(false);
    }
  }

  private async undo(undo: Parameters<MoneyTrackerApiService['undoAmazonReconciliation']>[0]) {
    try {
      await this.api.undoAmazonReconciliation(undo);
      await this.load();
      void this.paymentFacade.loadAll();
      this.notifications.success(this.i18n.t('amazon.undone'));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('amazon.undoFailed')));
    }
  }

  /** Starts the wizard over the data from the server, with the proposed pairs and suggestions. */
  private reset(reconciliation: AmazonReconciliation): void {
    this.charges.set(reconciliation.charges);
    this.payments.set(reconciliation.payments);
    this.ignored.set(new Set());
    this.pairs.set(
      new Map(
        reconciliation.matches.map((m) => [
          m.paymentId,
          { chargeId: m.chargeId, kind: m.isUncertain ? 'uncertain' : 'auto' } as AmazonPair,
        ]),
      ),
    );
    this.chosenCategories.set(new Map());
    for (const match of reconciliation.matches)
      this.applySuggestion(match.paymentId, match.chargeId);
    if (reconciliation.charges.length === 0 && this.step() > 1) this.step.set(1);
  }

  private applySuggestion(paymentId: string, chargeId: string): void {
    const suggested = this.chargeById().get(chargeId)?.suggestedCategoryId;
    if (suggested && !this.chosenCategories().has(paymentId))
      this.setCategory(paymentId, suggested);
  }
}
