import { Injectable, computed, inject } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { DateUtilService } from '../../shared/services/date-util.service';
import { ForecastOccurrenceRow, OccurrenceDeleteAction } from '../forecasts/forecast.models';
import { IncomeDataService } from './income-data.service';
import { IncomeFormService } from './income-form.service';
import { IncomeUIService } from './income-ui.service';
import { IncomeFormModel, IncomeRow } from './income.models';

@Injectable({ providedIn: 'root' })
export class IncomeFacadeService {
  private readonly i18n = inject(I18nService);

  get incomes() {
    return this.data.incomes;
  }
  get incomeOccurrences() {
    return this.data.incomeOccurrences;
  }
  get filteredIncomes() {
    return this.data.filteredIncomes;
  }
  get filteredOccurrences() {
    return this.data.filteredOccurrences;
  }
  get incomeTotal() {
    return this.data.incomeTotal;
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

  readonly incomeFilters = computed(() => ({
    descriptionFilter: this.data.descriptionFilter(),
    minAmount: this.data.minAmount(),
    maxAmount: this.data.maxAmount(),
  }));

  readonly hasActiveFilters = computed(() => {
    const filters = this.incomeFilters();
    return (
      !!filters.descriptionFilter.trim() || filters.minAmount !== null || filters.maxAmount !== null
    );
  });

  get incomeForm() {
    return this.form.form;
  }
  get isEditingIncome() {
    return this.form.isEditing;
  }
  get editingIncomeId() {
    return this.form.editingId;
  }

  get isSavingIncome() {
    return this.ui.isSavingIncome;
  }
  get successMessage() {
    return this.ui.successMessage;
  }
  get errorMessage() {
    return this.ui.errorMessage;
  }

  constructor(
    private readonly confirmationDialogService: ConfirmationDialogService,
    private readonly dateUtil: DateUtilService,
    private readonly data: IncomeDataService,
    private readonly form: IncomeFormService,
    private readonly ui: IncomeUIService,
  ) {}

  async submitIncome(): Promise<void> {
    const formValue = this.form.form();

    if (!formValue.description.trim() || !formValue.amount || !formValue.date) {
      this.ui.setErrorMessage(this.i18n.t('incomes.validation'));
      return;
    }

    this.ui.setSavingIncome(true);
    this.ui.clearMessages();

    try {
      const model: IncomeFormModel = {
        ...formValue,
        description: formValue.description.trim(),
        forecastOccurrenceId: formValue.forecastOccurrenceId || null,
      };

      if (this.form.isEditing()) {
        await this.data.updateIncome(this.form.editingId()!, model);
        this.ui.setSuccessMessage(this.i18n.t('incomes.updated'));
      } else {
        await this.data.createIncome(model);
        this.ui.setSuccessMessage(this.i18n.t('incomes.created'));
      }

      this.form.reset();
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('incomes.saveFailed')));
    } finally {
      this.ui.setSavingIncome(false);
    }
  }

  async deleteIncome(income: IncomeRow): Promise<void> {
    const occurrenceAction = await this.confirmIncomeDeletion(income);
    if (occurrenceAction === null) return;

    this.ui.clearMessages();

    try {
      await this.data.deleteIncome(income.id, occurrenceAction);
      this.ui.setSuccessMessage(this.i18n.t('incomes.deleted'), {
        label: this.i18n.t('common.undo'),
        run: () => this.restoreIncome(income),
      });

      if (this.form.editingId() === income.id) {
        this.form.reset();
      }
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('incomes.deleteFailed')));
    }
  }

  /** Undo of a delete: brings the income back (and its forecast back to recorded). */
  async restoreIncome(income: IncomeRow): Promise<void> {
    try {
      await this.data.restoreIncome(income.id);
      this.ui.setSuccessMessage(this.i18n.t('incomes.restored'));
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('incomes.restoreFailed')));
    }
  }

  startIncomeEdit(income: IncomeRow): void {
    this.form.startEdit(income);
    this.ui.clearMessages();
  }

  startIncomeFromOccurrence(occurrence: ForecastOccurrenceRow): void {
    this.form.startFromOccurrence(occurrence);
    this.ui.clearMessages();
  }

  cancelIncomeEdit(): void {
    this.form.reset();
    this.ui.clearMessages();
  }

  resetIncomeForm(): void {
    this.form.reset();
  }

  updateIncomeForm(changes: Partial<IncomeFormModel>): void {
    this.form.updateForm(changes);
  }

  clearIncomeForecastOccurrence(): void {
    this.form.clearForecastOccurrence();
  }

  onMonthChanged(month: string): void {
    this.data.setSelectedMonth(month);
  }

  setDescriptionFilter(description: string): void {
    this.data.setDescriptionFilter(description);
  }

  setAmountRange(min: number | null, max: number | null): void {
    this.data.setAmountRange(min, max);
  }

  applyIncomeFilters(): void {
    this.data.setSelectedMonth(this.data.selectedMonth());
  }

  resetFilters(): void {
    this.data.resetFilters();
  }

  resetIncomeFilters(): void {
    this.resetFilters();
  }

  async loadAll(): Promise<void> {
    await Promise.all([this.data.loadIncomes(), this.data.loadIncomeOccurrences()]);
  }

  updateIncomeFilters(filters: {
    descriptionFilter?: string;
    minAmount?: number | null;
    maxAmount?: number | null;
  }): void {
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
   * Asks for confirmation. When the income fulfilled a forecast occurrence whose date has passed,
   * a single dialog also asks what should happen to that occurrence.
   * Resolves to `null` when the user cancels.
   */
  private async confirmIncomeDeletion(
    income: IncomeRow,
  ): Promise<OccurrenceDeleteAction | undefined | null> {
    const isLinkedToPastOccurrence =
      !!income.forecastOccurrenceId &&
      !!income.forecastExpectedDate &&
      this.dateUtil.isPastDate(income.forecastExpectedDate);

    if (!isLinkedToPastOccurrence) {
      const confirmed = await this.confirmationDialogService.show({
        title: this.i18n.t('incomes.deleteTitle'),
        message: this.i18n.t('delete.simpleMessage', { name: income.description }),
        details: this.i18n.t('delete.simpleDetails'),
        confirmButtonText: this.i18n.t('common.delete'),
        isDangerous: true,
      });
      return confirmed ? undefined : null;
    }

    return this.confirmationDialogService.choose<OccurrenceDeleteAction>({
      title: this.i18n.t('incomes.deleteTitle'),
      message: this.i18n.t('delete.linkedMessage', { name: income.description }),
      details: this.i18n.t('delete.linkedDetails', {
        date: this.dateUtil.toDisplayDate(income.forecastExpectedDate!),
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
