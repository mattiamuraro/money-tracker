import { Injectable, inject } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { IncomeDataService } from '../incomes/income-data.service';
import { PaymentDataService } from '../payments/payment-data.service';
import { ForecastDataService } from './forecast-data.service';
import { ForecastFormService } from './forecast-form.service';
import { ForecastUIService } from './forecast-ui.service';
import {
  ForecastExpenseDefinition,
  ForecastExpenseFormModel,
  ForecastIncomeDefinition,
  ForecastIncomeFormModel,
  ForecastOccurrenceRow,
} from './forecast.models';

@Injectable({ providedIn: 'root' })
export class ForecastFacadeService {
  private readonly i18n = inject(I18nService);

  get recurrenceRuleTypes() {
    return this.data.recurrenceRuleTypes;
  }
  get incomeDefinitions() {
    return this.data.incomeDefinitions;
  }
  get expenseDefinitions() {
    return this.data.expenseDefinitions;
  }
  get incomeRows() {
    return this.data.incomeRows;
  }
  get expenseRows() {
    return this.data.expenseRows;
  }
  get incomeTotal() {
    return this.data.incomeTotal;
  }
  get expenseTotal() {
    return this.data.expenseTotal;
  }
  get balance() {
    return this.data.balance;
  }
  get upcomingIncomes() {
    return this.data.upcomingIncomes;
  }
  get upcomingExpenses() {
    return this.data.upcomingExpenses;
  }
  get rangeStart() {
    return this.data.rangeStart;
  }
  get rangeEnd() {
    return this.data.rangeEnd;
  }
  get rangeDays() {
    return this.data.rangeDays;
  }
  get isLoading() {
    return this.data.isLoading;
  }
  get hasLoaded() {
    return this.data.hasLoaded;
  }

  get incomeForm() {
    return this.form.incomeForm;
  }
  get isEditingIncome() {
    return this.form.isEditingIncome;
  }
  get editingIncomeId() {
    return this.form.editingIncomeId;
  }
  get editingExpenseId() {
    return this.form.editingExpenseId;
  }
  get expenseForm() {
    return this.form.expenseForm;
  }
  get isEditingExpense() {
    return this.form.isEditingExpense;
  }

  get isSavingIncome() {
    return this.ui.isSavingIncome;
  }
  get isSavingExpense() {
    return this.ui.isSavingExpense;
  }
  get successMessage() {
    return this.ui.successMessage;
  }
  get errorMessage() {
    return this.ui.errorMessage;
  }

  constructor(
    private readonly confirmationDialogService: ConfirmationDialogService,
    private readonly data: ForecastDataService,
    private readonly form: ForecastFormService,
    private readonly ui: ForecastUIService,
    private readonly paymentData: PaymentDataService,
    private readonly incomeData: IncomeDataService,
  ) {}

  async submitIncomeDefinition(): Promise<void> {
    const formValue = this.form.incomeForm();
    const selectedRecurrenceTypeId = formValue.forecastRecurrenceRuleTypeId.trim();
    const isOneTime = this.data.isOneTimeRecurrenceType(selectedRecurrenceTypeId);

    if (
      !selectedRecurrenceTypeId ||
      !formValue.description.trim() ||
      !formValue.amount ||
      !formValue.recurrenceStart ||
      (!isOneTime && formValue.interval < 1)
    ) {
      this.ui.setErrorMessage(this.i18n.t('forecasts.validationIncome'));
      return;
    }

    if (formValue.recurrenceEnd && formValue.recurrenceEnd < formValue.recurrenceStart) {
      this.ui.setErrorMessage(this.i18n.t('forecasts.endBeforeStart'));
      return;
    }

    this.ui.setSavingIncome(true);
    this.ui.clearMessages();

    try {
      const model: ForecastIncomeFormModel = {
        ...formValue,
        forecastRecurrenceRuleTypeId: selectedRecurrenceTypeId,
        interval: isOneTime ? 1 : formValue.interval,
        description: formValue.description.trim(),
      };

      if (this.form.isEditingIncome()) {
        await this.data.updateIncomeDefinition(this.form.editingIncomeId()!, model);
        this.ui.setSuccessMessage(this.i18n.t('forecasts.incomeUpdated'));
      } else {
        await this.data.createIncomeDefinition(model);
        this.ui.setSuccessMessage(this.i18n.t('forecasts.incomeCreated'));
      }

      await this.incomeData.loadIncomeOccurrences();
      this.form.resetIncomeForm();
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('forecasts.incomeSaveFailed')));
    } finally {
      this.ui.setSavingIncome(false);
    }
  }

  async deleteIncomeDefinition(definition: ForecastIncomeDefinition): Promise<void> {
    const confirmed = await this.confirmationDialogService.show({
      title: this.i18n.t('forecasts.deleteIncomeTitle'),
      message: this.i18n.t('forecasts.deleteIncomeMessage', { name: definition.description }),
      details: this.i18n.t('forecasts.deleteIncomeDetails'),
      confirmButtonText: this.i18n.t('common.delete'),
      isDangerous: true,
    });

    if (!confirmed) return;

    this.ui.clearMessages();

    try {
      await this.data.deleteIncomeDefinition(definition.id);
      await this.incomeData.loadIncomeOccurrences();
      this.ui.setSuccessMessage(this.i18n.t('forecasts.incomeDeleted'), {
        label: this.i18n.t('common.undo'),
        run: () => this.restoreIncomeDefinition(definition),
      });

      if (this.form.editingIncomeId() === definition.id) {
        this.form.resetIncomeForm();
      }
    } catch (error) {
      this.ui.setErrorMessage(
        getApiErrorMessage(error, this.i18n.t('forecasts.incomeDeleteFailed')),
      );
    }
  }

  /** Undo of a delete: reactivates the recurring item and its pending occurrences. */
  async restoreIncomeDefinition(definition: ForecastIncomeDefinition): Promise<void> {
    try {
      await this.data.restoreIncomeDefinition(definition.id);
      await this.incomeData.loadIncomeOccurrences();
      this.ui.setSuccessMessage(this.i18n.t('forecasts.incomeRestored'));
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('forecasts.restoreFailed')));
    }
  }

  startIncomeEdit(definition: ForecastIncomeDefinition): void {
    this.form.startIncomeEdit(definition);
    this.ui.clearMessages();
  }

  cancelIncomeEdit(): void {
    this.form.resetIncomeForm();
    this.ui.clearMessages();
  }

  updateIncomeForm(changes: Partial<ForecastIncomeFormModel>): void {
    this.form.updateIncomeForm(changes);
  }

  onIncomeRecurrenceTypeChanged(): void {
    const formValue = this.form.incomeForm();
    if (this.data.isOneTimeRecurrenceType(formValue.forecastRecurrenceRuleTypeId)) {
      this.updateIncomeForm({ interval: 1 });
    }
  }

  async submitExpenseDefinition(): Promise<void> {
    const formValue = this.form.expenseForm();
    const selectedRecurrenceTypeId = formValue.forecastRecurrenceRuleTypeId.trim();
    const isOneTime = this.data.isOneTimeRecurrenceType(selectedRecurrenceTypeId);

    if (
      !selectedRecurrenceTypeId ||
      !formValue.description.trim() ||
      !formValue.amount ||
      !formValue.recurrenceStart ||
      (!isOneTime && formValue.interval < 1)
    ) {
      this.ui.setErrorMessage(this.i18n.t('forecasts.validationExpense'));
      return;
    }

    if (formValue.recurrenceEnd && formValue.recurrenceEnd < formValue.recurrenceStart) {
      this.ui.setErrorMessage(this.i18n.t('forecasts.endBeforeStart'));
      return;
    }

    if (!formValue.paymentCategoryId) {
      this.ui.setErrorMessage(this.i18n.t('forecasts.categoryRequired'));
      return;
    }

    this.ui.setSavingExpense(true);
    this.ui.clearMessages();

    try {
      const model: ForecastExpenseFormModel = {
        ...formValue,
        forecastRecurrenceRuleTypeId: selectedRecurrenceTypeId,
        interval: isOneTime ? 1 : formValue.interval,
        description: formValue.description.trim(),
      };

      if (this.form.isEditingExpense()) {
        await this.data.updateExpenseDefinition(this.form.editingExpenseId()!, model);
        this.ui.setSuccessMessage(this.i18n.t('forecasts.expenseUpdated'));
      } else {
        await this.data.createExpenseDefinition(model);
        this.ui.setSuccessMessage(this.i18n.t('forecasts.expenseCreated'));
      }

      await this.paymentData.loadPaymentOccurrences();
      this.form.resetExpenseForm();
    } catch (error) {
      this.ui.setErrorMessage(
        getApiErrorMessage(error, this.i18n.t('forecasts.expenseSaveFailed')),
      );
    } finally {
      this.ui.setSavingExpense(false);
    }
  }

  async deleteExpenseDefinition(definition: ForecastExpenseDefinition): Promise<void> {
    const confirmed = await this.confirmationDialogService.show({
      title: this.i18n.t('forecasts.deleteExpenseTitle'),
      message: this.i18n.t('forecasts.deleteExpenseMessage', { name: definition.description }),
      details: this.i18n.t('forecasts.deleteExpenseDetails'),
      confirmButtonText: this.i18n.t('common.delete'),
      isDangerous: true,
    });

    if (!confirmed) return;

    this.ui.clearMessages();

    try {
      await this.data.deleteExpenseDefinition(definition.id);
      await this.paymentData.loadPaymentOccurrences();
      this.ui.setSuccessMessage(this.i18n.t('forecasts.expenseDeleted'), {
        label: this.i18n.t('common.undo'),
        run: () => this.restoreExpenseDefinition(definition),
      });

      if (this.form.editingExpenseId() === definition.id) {
        this.form.resetExpenseForm();
      }
    } catch (error) {
      this.ui.setErrorMessage(
        getApiErrorMessage(error, this.i18n.t('forecasts.expenseDeleteFailed')),
      );
    }
  }

  /** Undo of a delete: reactivates the recurring item and its pending occurrences. */
  async restoreExpenseDefinition(definition: ForecastExpenseDefinition): Promise<void> {
    try {
      await this.data.restoreExpenseDefinition(definition.id);
      await this.paymentData.loadPaymentOccurrences();
      this.ui.setSuccessMessage(this.i18n.t('forecasts.expenseRestored'));
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('forecasts.restoreFailed')));
    }
  }

  startExpenseEdit(definition: ForecastExpenseDefinition): void {
    this.form.startExpenseEdit(definition);
    this.ui.clearMessages();
  }

  cancelExpenseEdit(): void {
    this.form.resetExpenseForm();
    this.ui.clearMessages();
  }

  updateExpenseForm(changes: Partial<ForecastExpenseFormModel>): void {
    this.form.updateExpenseForm(changes);
  }

  resetIncomeForm(): void {
    this.form.resetIncomeForm();
  }

  resetExpenseForm(): void {
    this.form.resetExpenseForm();
  }

  onExpenseRecurrenceTypeChanged(): void {
    const formValue = this.form.expenseForm();
    if (this.data.isOneTimeRecurrenceType(formValue.forecastRecurrenceRuleTypeId)) {
      this.updateExpenseForm({ interval: 1 });
    }
  }

  getRecurrenceTypeLabel(typeId: string): string {
    return this.data.getRecurrenceTypeLabel(typeId);
  }

  getRecurrenceSummary(typeId: string, interval: number): string {
    return this.data.getRecurrenceSummary(typeId, interval);
  }

  isOneTimeRecurrenceTypeSelected(): boolean {
    return this.data.isOneTimeRecurrenceType(this.form.expenseForm().forecastRecurrenceRuleTypeId);
  }

  isOneTimeForecastIncomeRecurrenceTypeSelected(): boolean {
    return this.data.isOneTimeRecurrenceType(this.form.incomeForm().forecastRecurrenceRuleTypeId);
  }

  async discardForecastOccurrence(
    occurrence: ForecastOccurrenceRow,
    isIncome: boolean,
  ): Promise<void> {
    const confirmed = await this.confirmationDialogService.show({
      title: this.i18n.t('forecasts.discardTitle'),
      message: this.i18n.t('forecasts.discardMessage', {
        name: occurrence.description,
        date: formatDisplayDate(occurrence.expectedDate, this.i18n.locale),
      }),
      details: this.i18n.t('forecasts.discardDetails'),
      confirmButtonText: this.i18n.t('common.discard'),
      isDangerous: true,
    });

    if (!confirmed) return;

    this.ui.clearMessages();

    try {
      if (isIncome) {
        await this.data.discardIncomeOccurrence(occurrence.id);
      } else {
        await this.data.discardExpenseOccurrence(occurrence.id);
      }
      await this.reloadAfterOccurrenceChange(isIncome);

      this.ui.setSuccessMessage(this.i18n.t('forecasts.discarded'), {
        label: this.i18n.t('common.undo'),
        run: () => this.reopenForecastOccurrence(occurrence, isIncome),
      });
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('forecasts.discardFailed')));
    }
  }

  /** Undo of a discard: the occurrence goes back to pending. */
  async reopenForecastOccurrence(
    occurrence: ForecastOccurrenceRow,
    isIncome: boolean,
  ): Promise<void> {
    try {
      if (isIncome) {
        await this.data.reopenIncomeOccurrence(occurrence.id);
      } else {
        await this.data.reopenExpenseOccurrence(occurrence.id);
      }
      await this.reloadAfterOccurrenceChange(isIncome);
      this.ui.setSuccessMessage(this.i18n.t('forecasts.reopened'));
    } catch (error) {
      this.ui.setErrorMessage(getApiErrorMessage(error, this.i18n.t('forecasts.reopenFailed')));
    }
  }

  private async reloadAfterOccurrenceChange(isIncome: boolean): Promise<void> {
    await Promise.all(
      isIncome
        ? [
            this.incomeData.loadIncomeOccurrences(),
            this.incomeData.loadIncomes(),
            this.data.loadRows(),
          ]
        : [
            this.paymentData.loadPaymentOccurrences(),
            this.paymentData.loadPayments(),
            this.data.loadRows(),
          ],
    );
  }

  isOneTimeRecurrenceType(typeId: string): boolean {
    return this.data.isOneTimeRecurrenceType(typeId);
  }

  setDateRange(start: string, end: string): void {
    this.data.setDateRange(start, end);
  }

  setUpcomingWindow(days: number): void {
    this.data.setUpcomingWindow(days);
  }

  getRecurrenceUnit(typeId: string, interval: number): string {
    return this.data.getRecurrenceUnit(typeId, interval);
  }

  getRecurrenceTypeName(typeId: string): string {
    return this.data.getRecurrenceTypeName(typeId);
  }

  async loadAll(force = false): Promise<void> {
    await Promise.all([
      this.data.loadRecurrenceRuleTypes(force),
      this.data.loadDefinitions(),
      this.data.loadRows(),
    ]);
  }
}

function formatDisplayDate(value: string, locale: string): string {
  const parsed = new Date(`${value.slice(0, 10)}T00:00:00`);
  return Number.isNaN(parsed.getTime())
    ? value
    : new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'short', year: 'numeric' }).format(
        parsed,
      );
}
