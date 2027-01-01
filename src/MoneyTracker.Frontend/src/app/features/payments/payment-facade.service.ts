import { Injectable, computed, inject } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { DateUtilService } from '../../shared/services/date-util.service';
import { ForecastOccurrenceRow, OccurrenceDeleteAction } from '../forecasts/forecast.models';
import { PaymentDataService } from './payment-data.service';
import { PaymentFormService } from './payment-form.service';
import { CategoryFormService } from './category-form.service';
import { PaymentUIService } from './payment-ui.service';
import {
  PaymentCategory,
  PaymentCategoryFormModel,
  PaymentFormModel,
  PaymentRow,
} from './payment.models';

@Injectable({ providedIn: 'root' })
export class PaymentFacadeService {
  private readonly i18n = inject(I18nService);

  get categories() {
    return this.data.categories;
  }
  get payments() {
    return this.data.payments;
  }
  get paymentOccurrences() {
    return this.data.paymentOccurrences;
  }
  get filteredPayments() {
    return this.data.filteredPayments;
  }
  get filteredOccurrences() {
    return this.data.filteredOccurrences;
  }
  get paymentTotal() {
    return this.data.paymentTotal;
  }
  get combinedTotal() {
    return this.data.combinedTotal;
  }
  get selectedMonth() {
    return this.data.selectedMonth;
  }
  get isLoading() {
    return this.data.isLoading;
  }
  get hasLoaded() {
    return this.data.hasLoaded;
  }
  get occurrenceTotal() {
    return this.data.occurrenceTotal;
  }

  readonly hasCategories = computed(() => this.data.categories().length > 0);

  readonly paymentFilters = computed(() => ({
    categoryId: this.data.categoryFilter(),
    descriptionFilter: this.data.descriptionFilter(),
    minAmount: this.data.minAmount(),
    maxAmount: this.data.maxAmount(),
  }));

  readonly hasActiveFilters = computed(() => {
    const filters = this.paymentFilters();
    return (
      !!filters.categoryId ||
      !!filters.descriptionFilter.trim() ||
      filters.minAmount !== null ||
      filters.maxAmount !== null
    );
  });

  get paymentForm() {
    return this.form.form;
  }
  get isEditingPayment() {
    return this.form.isEditing;
  }
  get editingPaymentId() {
    return this.form.editingId;
  }
  get categoryForm() {
    return this.categoryFormService.form;
  }
  get isEditingCategory() {
    return this.categoryFormService.isEditing;
  }
  get editingCategoryId() {
    return this.categoryFormService.editingId;
  }

  get isSavingPayment() {
    return this.ui.isSavingPayment;
  }
  get isSavingCategory() {
    return this.ui.isSavingCategory;
  }
  get successMessage() {
    return this.ui.successMessage;
  }
  get errorMessage() {
    return this.ui.errorMessage;
  }

  constructor(
    private readonly apiService: MoneyTrackerApiService,
    private readonly confirmationDialogService: ConfirmationDialogService,
    private readonly dateUtil: DateUtilService,
    private readonly data: PaymentDataService,
    private readonly form: PaymentFormService,
    private readonly categoryFormService: CategoryFormService,
    private readonly ui: PaymentUIService,
  ) {}

  async submitPayment(): Promise<void> {
    const formValue = this.form.form();

    if (
      !formValue.description.trim() ||
      !formValue.paymentCategoryId ||
      !formValue.amount ||
      !formValue.date
    ) {
      this.ui.setErrorMessage(this.i18n.t('payments.validation'));
      return;
    }

    this.ui.setSavingPayment(true);
    this.ui.clearMessages();

    try {
      const model: PaymentFormModel = {
        ...formValue,
        description: formValue.description.trim(),
        forecastOccurrenceId: formValue.forecastOccurrenceId || null,
      };

      if (this.form.isEditing()) {
        await this.data.updatePayment(this.form.editingId()!, model);
        this.ui.setSuccessMessage(this.i18n.t('payments.updated'));
      } else {
        await this.data.createPayment(model);
        this.ui.setSuccessMessage(this.i18n.t('payments.created'));
      }

      this.form.reset();
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('payments.saveFailed')));
    } finally {
      this.ui.setSavingPayment(false);
    }
  }

  async deletePayment(payment: PaymentRow): Promise<void> {
    const occurrenceAction = await this.confirmPaymentDeletion(payment);
    if (occurrenceAction === null) return;

    this.ui.clearMessages();

    try {
      await this.data.deletePayment(payment.id, occurrenceAction);
      this.ui.setSuccessMessage(this.i18n.t('payments.deleted'), {
        label: this.i18n.t('common.undo'),
        run: () => this.restorePayment(payment),
      });

      if (this.form.editingId() === payment.id) {
        this.form.reset();
      }
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('payments.deleteFailed')));
    }
  }

  /** Undo of a delete: brings the payment back (and its forecast back to recorded). */
  async restorePayment(payment: PaymentRow): Promise<void> {
    try {
      await this.apiService.restorePayment(payment.id);
      await Promise.all([this.data.loadPayments(), this.data.loadPaymentOccurrences()]);
      this.ui.setSuccessMessage(this.i18n.t('payments.restored'));
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('payments.restoreFailed')));
    }
  }

  startPaymentEdit(payment: PaymentRow): void {
    this.form.startEdit(payment);
    this.ui.clearMessages();
  }

  startPaymentFromOccurrence(occurrence: ForecastOccurrenceRow): void {
    this.form.startFromOccurrence(occurrence);
    this.ui.clearMessages();
  }

  cancelPaymentEdit(): void {
    this.form.reset();
    this.ui.clearMessages();
  }

  resetPaymentForm(): void {
    this.form.reset();
  }

  updatePaymentForm(changes: Partial<PaymentFormModel>): void {
    this.form.updateForm(changes);
  }

  clearPaymentForecastOccurrence(): void {
    this.form.clearForecastOccurrence();
  }

  async submitCategory(): Promise<void> {
    const formValue = this.categoryFormService.form();
    const name = formValue.name.trim();
    const code = formValue.code.trim().toUpperCase();

    if (!name || !code) {
      this.ui.setErrorMessage(this.i18n.t('categories.validation'));
      return;
    }

    this.ui.setSavingCategory(true);
    this.ui.clearMessages();

    try {
      const model: PaymentCategoryFormModel = { name, code };

      if (this.categoryFormService.isEditing()) {
        await this.apiService.updateCategory(this.categoryFormService.editingId()!, model);
        this.ui.setSuccessMessage(this.i18n.t('categories.updated'));
      } else {
        await this.apiService.createCategory(model);
        this.ui.setSuccessMessage(this.i18n.t('categories.created'));
      }

      await this.data.loadCategories(true);
      this.categoryFormService.reset();
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('categories.saveFailed')));
    } finally {
      this.ui.setSavingCategory(false);
    }
  }

  async deleteCategory(category: PaymentCategory): Promise<void> {
    const confirmed = await this.confirmationDialogService.show({
      title: this.i18n.t('categories.deleteTitle'),
      message: this.i18n.t('categories.deleteMessage', { name: category.name }),
      details: this.i18n.t('categories.deleteDetails'),
      confirmButtonText: this.i18n.t('common.delete'),
      isDangerous: true,
    });

    if (!confirmed) return;

    this.ui.clearMessages();

    try {
      await this.apiService.deleteCategory(category.id);
      await this.data.loadCategories(true);
      this.ui.setSuccessMessage(this.i18n.t('categories.deleted'), {
        label: this.i18n.t('common.undo'),
        run: () => this.restoreCategory(category),
      });

      if (this.categoryFormService.editingId() === category.id) {
        this.categoryFormService.reset();
      }

      if (this.form.form().paymentCategoryId === category.id) {
        this.form.updateForm({ paymentCategoryId: '' });
      }
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('categories.deleteFailed')));
    }
  }

  /** Undo of a category delete: an unused category can simply be created again. */
  async restoreCategory(category: PaymentCategory): Promise<void> {
    try {
      await this.apiService.createCategory({ name: category.name, code: category.code });
      await this.data.loadCategories(true);
      this.ui.setSuccessMessage(this.i18n.t('categories.restored'));
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('categories.restoreFailed')));
    }
  }

  startCategoryEdit(category: PaymentCategory): void {
    this.categoryFormService.startEdit(category);
    this.ui.clearMessages();
  }

  cancelCategoryEdit(): void {
    this.categoryFormService.reset();
    this.ui.clearMessages();
  }

  resetCategoryForm(): void {
    this.categoryFormService.reset();
  }

  updateCategoryForm(changes: Partial<PaymentCategoryFormModel>): void {
    this.categoryFormService.updateForm(changes);
  }

  onMonthChanged(month: string): void {
    this.data.setSelectedMonth(month);
  }

  onPaymentMonthChanged(month: string): void {
    this.onMonthChanged(month);
  }

  setCategoryFilter(categoryId: string): void {
    this.data.setCategoryFilter(categoryId);
  }

  setDescriptionFilter(description: string): void {
    this.data.setDescriptionFilter(description);
  }

  setAmountRange(min: number | null, max: number | null): void {
    this.data.setAmountRange(min, max);
  }

  applyPaymentFilters(): void {
    this.data.setSelectedMonth(this.data.selectedMonth());
  }

  resetFilters(): void {
    this.data.resetFilters();
  }

  resetPaymentFilters(): void {
    this.resetFilters();
  }

  async loadAll(force = false): Promise<void> {
    await Promise.all([
      this.data.loadCategories(force),
      this.data.loadPayments(),
      this.data.loadPaymentOccurrences(),
    ]);
  }

  async loadCategoriesOnly(force = false): Promise<void> {
    await this.data.loadCategories(force);
  }

  updatePaymentFilters(filters: {
    categoryId?: string;
    descriptionFilter?: string;
    minAmount?: number | null;
    maxAmount?: number | null;
  }): void {
    if (filters.categoryId !== undefined) {
      this.setCategoryFilter(filters.categoryId);
    }
    if (filters.descriptionFilter !== undefined) {
      this.setDescriptionFilter(filters.descriptionFilter);
    }

    const minAmount =
      filters.minAmount !== undefined ? toAmountOrNull(filters.minAmount) : this.data.minAmount();
    const maxAmount =
      filters.maxAmount !== undefined ? toAmountOrNull(filters.maxAmount) : this.data.maxAmount();
    this.setAmountRange(minAmount, maxAmount);
  }

  /**
   * Asks for confirmation. When the payment fulfilled a forecast occurrence whose date has passed,
   * a single dialog also asks what should happen to that occurrence.
   * Resolves to `null` when the user cancels.
   */
  private async confirmPaymentDeletion(
    payment: PaymentRow,
  ): Promise<OccurrenceDeleteAction | undefined | null> {
    const isLinkedToPastOccurrence =
      !!payment.forecastOccurrenceId &&
      !!payment.forecastExpectedDate &&
      this.dateUtil.isPastDate(payment.forecastExpectedDate);

    if (!isLinkedToPastOccurrence) {
      const confirmed = await this.confirmationDialogService.show({
        title: this.i18n.t('payments.deleteTitle'),
        message: this.i18n.t('delete.simpleMessage', { name: payment.description }),
        details: this.i18n.t('delete.simpleDetails'),
        confirmButtonText: this.i18n.t('common.delete'),
        isDangerous: true,
      });
      return confirmed ? undefined : null;
    }

    return this.confirmationDialogService.choose<OccurrenceDeleteAction>({
      title: this.i18n.t('payments.deleteTitle'),
      message: this.i18n.t('delete.linkedMessage', { name: payment.description }),
      details: this.i18n.t('delete.linkedDetails', {
        date: this.dateUtil.toDisplayDate(payment.forecastExpectedDate!),
      }),
      choices: [
        { value: 'Skip', label: this.i18n.t('delete.skipForecast'), variant: 'danger' },
        { value: 'Reopen', label: this.i18n.t('delete.keepForecast'), variant: 'primary' },
      ],
    });
  }
}

function toAmountOrNull(value: number | string | null): number | null {
  if (value === null || value === '') return null;
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : null;
}
