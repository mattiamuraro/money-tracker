import { Injectable, computed, inject, signal } from '@angular/core';
import { MoneyTrackerApiService } from '../../../money-tracker-api.service';
import { I18nService } from '../../../i18n/i18n.service';
import { ConfirmationDialogService } from '../../../shared/services/confirmation-dialog.service';
import { NotificationService } from '../../../shared/services/notification.service';
import { getApiErrorMessage } from '../../../shared/utils/api-error';
import { PaymentCategory } from '../../payments/payment.models';
import { Budget, BudgetFormModel } from './budget.models';

/** A category in the budget form: free, already in the edited budget, or taken by another one. */
export interface BudgetCategoryOption {
  id: string;
  name: string;
  selected: boolean;
  /** Name of the other budget the category belongs to; the category cannot be picked. */
  takenBy: string | null;
}

const sum = (values: number[]) => values.reduce((total, value) => total + Number(value), 0);

/**
 * Monthly budgets ("Food", "Casa e varie"...): each one groups payment categories whose spending
 * erodes it. In the cash projection whatever is left of every budget counts as an expected expense,
 * which covers the generic spending that has no recurring forecast.
 */
@Injectable({ providedIn: 'root' })
export class BudgetFacadeService {
  private readonly api = inject(MoneyTrackerApiService);
  private readonly i18n = inject(I18nService);
  private readonly notifications = inject(NotificationService);
  private readonly confirmation = inject(ConfirmationDialogService);

  readonly budgets = signal<Budget[]>([]);
  readonly categories = signal<PaymentCategory[]>([]);
  readonly isLoading = signal(false);
  readonly hasLoaded = signal(false);
  readonly loadError = signal<string | null>(null);

  readonly form = signal<BudgetFormModel>(this.emptyForm());
  readonly editingId = signal<string | null>(null);
  readonly isSaving = signal(false);
  readonly isEditing = computed(() => this.editingId() !== null);

  readonly totalBudget = computed(() => sum(this.budgets().map((b) => b.monthlyAmount)));
  readonly totalSpent = computed(() => sum(this.budgets().map((b) => b.spent)));
  readonly totalPlanned = computed(() => sum(this.budgets().map((b) => b.planned)));
  /** Still expected this month: the part of each budget not yet eroded, never below zero. */
  readonly totalReserve = computed(() => sum(this.budgets().map((b) => Math.max(0, b.remaining))));
  readonly overBudget = computed(() => this.budgets().filter((b) => b.remaining < 0));

  readonly categoryOptions = computed<BudgetCategoryOption[]>(() => {
    const editingId = this.editingId();
    const selected = new Set(this.form().categoryIds);
    const owners = new Map<string, string>();
    for (const budget of this.budgets()) {
      if (budget.id === editingId) continue;
      for (const category of budget.categories) owners.set(category.id, budget.name);
    }
    return [...this.categories()]
      .sort((a, b) => a.name.localeCompare(b.name))
      .map((c) => ({
        id: c.id,
        name: c.name,
        selected: selected.has(c.id),
        takenBy: owners.get(c.id) ?? null,
      }));
  });

  /** Categories not eroding any budget: their spending is in the projection only when forecast. */
  readonly unassignedCategories = computed(() => {
    const assigned = new Set(this.budgets().flatMap((b) => b.categories.map((c) => c.id)));
    return this.categories()
      .filter((c) => !assigned.has(c.id))
      .sort((a, b) => a.name.localeCompare(b.name));
  });

  /** Share of the budget used (spent + planned), 0–100+. */
  usage(budget: Budget): number {
    if (!budget.monthlyAmount) return 0;
    return Math.round(((budget.spent + budget.planned) / budget.monthlyAmount) * 100);
  }

  async load(): Promise<void> {
    this.isLoading.set(true);
    try {
      const [budgets, categories] = await Promise.all([
        this.api.getBudgets(),
        this.api.getCategories(),
      ]);
      this.budgets.set(budgets);
      this.categories.set(categories);
      this.loadError.set(null);
    } catch (error) {
      this.loadError.set(getApiErrorMessage(error, this.i18n.t('budgets.loadFailed')));
    } finally {
      this.isLoading.set(false);
      this.hasLoaded.set(true);
    }
  }

  updateForm(patch: Partial<BudgetFormModel>): void {
    this.form.update((current) => ({ ...current, ...patch }));
  }

  toggleCategory(categoryId: string): void {
    this.form.update((current) => ({
      ...current,
      categoryIds: current.categoryIds.includes(categoryId)
        ? current.categoryIds.filter((id) => id !== categoryId)
        : [...current.categoryIds, categoryId],
    }));
  }

  startEdit(budget: Budget): void {
    this.editingId.set(budget.id);
    this.form.set({
      name: budget.name,
      monthlyAmount: Number(budget.monthlyAmount),
      categoryIds: budget.categories.map((c) => c.id),
    });
  }

  resetForm(): void {
    this.editingId.set(null);
    this.form.set(this.emptyForm());
  }

  async submit(): Promise<void> {
    if (this.isSaving()) return;
    if (this.form().categoryIds.length === 0) {
      this.notifications.error(this.i18n.t('budgets.categoriesRequired'));
      return;
    }
    const id = this.editingId();
    this.isSaving.set(true);
    try {
      if (id) await this.api.updateBudget(id, this.form());
      else await this.api.createBudget(this.form());
      this.notifications.success(this.i18n.t(id ? 'budgets.updated' : 'budgets.created'));
      this.resetForm();
      await this.load();
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('budgets.saveFailed')));
    } finally {
      this.isSaving.set(false);
    }
  }

  async delete(budget: Budget): Promise<void> {
    const confirmed = await this.confirmation.show({
      title: this.i18n.t('budgets.deleteTitle'),
      message: this.i18n.t('budgets.deleteMessage', { name: budget.name }),
      confirmButtonText: this.i18n.t('common.delete'),
      isDangerous: true,
    });
    if (!confirmed) return;

    try {
      await this.api.deleteBudget(budget.id);
      if (this.editingId() === budget.id) this.resetForm();
      await this.load();
      this.notifications.success(this.i18n.t('budgets.deleted'), undefined, {
        label: this.i18n.t('common.undo'),
        run: () => this.restore(budget),
      });
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('budgets.deleteFailed')));
    }
  }

  async restore(budget: Budget): Promise<void> {
    try {
      await this.api.restoreBudget(budget.id);
      await this.load();
      this.notifications.success(this.i18n.t('budgets.restored'));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('budgets.restoreFailed')));
    }
  }

  private emptyForm(): BudgetFormModel {
    return { name: '', monthlyAmount: null, categoryIds: [] };
  }
}
