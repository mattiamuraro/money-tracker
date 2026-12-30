import { Injectable, computed, inject, signal } from '@angular/core';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { I18nService } from '../../i18n/i18n.service';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { NotificationService } from '../../shared/services/notification.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { Receivable, ReceivableFormModel } from './receivable.models';

const toDateInput = (date: Date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
const todayInput = () => toDateInput(new Date());
const endOfMonthInput = () => {
  const now = new Date();
  return toDateInput(new Date(now.getFullYear(), now.getMonth() + 1, 0));
};

const sum = (items: Receivable[]) => items.reduce((total, r) => total + Number(r.amount), 0);

/**
 * Receivables: money others owe you, with reason (causale), debtor (provenienza), amount,
 * start date and expected close date. Open ones count in the net worth and, when their
 * expected close date falls in the month, in the end-of-month projection.
 */
@Injectable({ providedIn: 'root' })
export class ReceivableFacadeService {
  private readonly api = inject(MoneyTrackerApiService);
  private readonly i18n = inject(I18nService);
  private readonly notifications = inject(NotificationService);
  private readonly confirmation = inject(ConfirmationDialogService);

  readonly receivables = signal<Receivable[]>([]);
  readonly isLoading = signal(false);
  readonly hasLoaded = signal(false);
  readonly loadError = signal<string | null>(null);

  readonly form = signal<ReceivableFormModel>(this.emptyForm());
  readonly editingId = signal<string | null>(null);
  readonly isSaving = signal(false);
  readonly isEditing = computed(() => this.editingId() !== null);

  readonly open = computed(() => this.receivables().filter((r) => !r.closedDate));
  readonly closed = computed(() => this.receivables().filter((r) => !!r.closedDate));
  readonly openTotal = computed(() => sum(this.open()));

  /** Open receivables whose expected close date has passed. */
  readonly overdue = computed(() => {
    const today = todayInput();
    return this.open().filter((r) => !!r.expectedCloseDate && r.expectedCloseDate < today);
  });
  readonly overdueTotal = computed(() => sum(this.overdue()));

  /** Open receivables expected from today to the end of the current month. */
  readonly dueThisMonth = computed(() => {
    const [today, end] = [todayInput(), endOfMonthInput()];
    return this.open().filter(
      (r) => !!r.expectedCloseDate && r.expectedCloseDate >= today && r.expectedCloseDate <= end,
    );
  });
  readonly dueThisMonthTotal = computed(() => sum(this.dueThisMonth()));

  isOverdue(receivable: Receivable): boolean {
    return (
      !receivable.closedDate &&
      !!receivable.expectedCloseDate &&
      receivable.expectedCloseDate < todayInput()
    );
  }

  async load(): Promise<void> {
    this.isLoading.set(true);
    try {
      const receivables = await this.api.getReceivables();
      this.receivables.set(
        receivables.map((r) => ({
          ...r,
          startDate: r.startDate.slice(0, 10),
          expectedCloseDate: r.expectedCloseDate?.slice(0, 10) ?? null,
          closedDate: r.closedDate?.slice(0, 10) ?? null,
        })),
      );
      this.loadError.set(null);
    } catch (error) {
      this.loadError.set(getApiErrorMessage(error, this.i18n.t('receivables.loadFailed')));
    } finally {
      this.isLoading.set(false);
      this.hasLoaded.set(true);
    }
  }

  updateForm(patch: Partial<ReceivableFormModel>): void {
    this.form.update((current) => ({ ...current, ...patch }));
  }

  startEdit(receivable: Receivable): void {
    this.editingId.set(receivable.id);
    this.form.set({
      description: receivable.description,
      counterparty: receivable.counterparty,
      amount: Number(receivable.amount),
      startDate: receivable.startDate,
      expectedCloseDate: receivable.expectedCloseDate ?? '',
    });
  }

  resetForm(): void {
    this.editingId.set(null);
    this.form.set(this.emptyForm());
  }

  async submit(): Promise<void> {
    if (this.isSaving()) return;
    const id = this.editingId();
    this.isSaving.set(true);
    try {
      if (id) await this.api.updateReceivable(id, this.form());
      else await this.api.createReceivable(this.form());
      this.notifications.success(this.i18n.t(id ? 'receivables.updated' : 'receivables.created'));
      this.resetForm();
      await this.load();
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('receivables.saveFailed')));
    } finally {
      this.isSaving.set(false);
    }
  }

  /** Marks the receivable as collected today; the toast offers to undo. */
  async close(receivable: Receivable): Promise<void> {
    try {
      await this.api.closeReceivable(receivable.id, todayInput());
      if (this.editingId() === receivable.id) this.resetForm();
      await this.load();
      this.notifications.success(this.i18n.t('receivables.closed'), undefined, {
        label: this.i18n.t('common.undo'),
        run: () => this.reopen(receivable),
      });
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('receivables.closeFailed')));
    }
  }

  async reopen(receivable: Receivable): Promise<void> {
    try {
      await this.api.reopenReceivable(receivable.id);
      await this.load();
      this.notifications.success(this.i18n.t('receivables.reopened'));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('receivables.saveFailed')));
    }
  }

  async delete(receivable: Receivable): Promise<void> {
    const confirmed = await this.confirmation.show({
      title: this.i18n.t('receivables.deleteTitle'),
      message: this.i18n.t('receivables.deleteMessage', { name: receivable.description }),
      confirmButtonText: this.i18n.t('common.delete'),
      isDangerous: true,
    });
    if (!confirmed) return;

    try {
      await this.api.deleteReceivable(receivable.id);
      if (this.editingId() === receivable.id) this.resetForm();
      await this.load();
      this.notifications.success(this.i18n.t('receivables.deleted'), undefined, {
        label: this.i18n.t('common.undo'),
        run: () => this.restore(receivable),
      });
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('receivables.deleteFailed')));
    }
  }

  async restore(receivable: Receivable): Promise<void> {
    try {
      await this.api.restoreReceivable(receivable.id);
      await this.load();
      this.notifications.success(this.i18n.t('receivables.restored'));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('receivables.restoreFailed')));
    }
  }

  private emptyForm(): ReceivableFormModel {
    return {
      description: '',
      counterparty: '',
      amount: null,
      startDate: todayInput(),
      expectedCloseDate: '',
    };
  }
}
