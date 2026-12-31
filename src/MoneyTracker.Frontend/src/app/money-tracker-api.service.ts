import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  Account,
  AccountFormModel,
  AccountType,
  BalanceProjection,
  InvestmentValuation,
  ProjectionBenchmark,
} from './features/accounts/account.models';
import {
  ForecastExpenseDefinition,
  ForecastExpenseFormModel,
  ForecastExpenseRow,
  ForecastIncomeDefinition,
  ForecastIncomeFormModel,
  ForecastIncomeRow,
  ForecastOccurrenceRow,
  ForecastRecurrenceRuleTypeOption,
  OccurrenceDeleteAction,
} from './features/forecasts/forecast.models';
import {
  ImportOptions,
  TransactionImportPreview,
  TransactionImportResult,
} from './features/import/import.models';
import { IncomeFormModel, IncomeQuery, IncomeRow } from './features/incomes/income.models';
import { PaginatedResponse } from './shared/models/pagination.models';
import { Receivable, ReceivableFormModel } from './features/receivables/receivable.models';
import { Budget, BudgetFormModel } from './features/forecasts/budgets/budget.models';
import {
  AmazonExport,
  AmazonImportResult,
  AmazonReconciliation,
  AmazonReconciliationRequest,
  AmazonReconciliationResult,
  AmazonReconciliationUndo,
} from './features/amazon/amazon.models';
import {
  PaymentCategory,
  PaymentCategoryFormModel,
  PaymentFormModel,
  PaymentQuery,
  PaymentRow,
} from './features/payments/payment.models';

@Injectable({
  providedIn: 'root',
})
export class MoneyTrackerApiService {
  private readonly apiBaseUrl = '/api/v1';

  constructor(private readonly httpClient: HttpClient) {}

  getAccountTypes(): Promise<AccountType[]> {
    return firstValueFrom(this.httpClient.get<AccountType[]>(`${this.apiBaseUrl}/account-types`));
  }

  getAccounts(): Promise<Account[]> {
    return firstValueFrom(this.httpClient.get<Account[]>(`${this.apiBaseUrl}/accounts`));
  }

  createAccount(model: AccountFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/accounts`, this.toAccountBody(model)),
    );
  }

  updateAccount(id: string, model: AccountFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(`${this.apiBaseUrl}/accounts/${id}`, this.toAccountBody(model)),
    );
  }

  deleteAccount(id: string): Promise<void> {
    return firstValueFrom(this.httpClient.delete<void>(`${this.apiBaseUrl}/accounts/${id}`));
  }

  restoreAccount(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/accounts/${id}/restore`, {}),
    );
  }

  /** Projected balance at the end of `month` (`YYYY-MM`), investments valued as requested. */
  getBalanceProjection(
    month: string,
    investments: InvestmentValuation = 'market',
  ): Promise<BalanceProjection> {
    return firstValueFrom(
      this.httpClient.get<BalanceProjection>(`${this.apiBaseUrl}/accounts/projection`, {
        params: new HttpParams().set('month', month).set('investments', investments),
      }),
    );
  }

  /** Projected balance at the end of `date` (`YYYY-MM-DD`), investments valued as requested. */
  getBalanceProjectionAt(
    date: string,
    investments: InvestmentValuation = 'market',
  ): Promise<BalanceProjection> {
    return firstValueFrom(
      this.httpClient.get<BalanceProjection>(`${this.apiBaseUrl}/accounts/projection`, {
        params: new HttpParams().set('date', date).set('investments', investments),
      }),
    );
  }

  getProjectionBenchmarks(): Promise<ProjectionBenchmark[]> {
    return firstValueFrom(
      this.httpClient.get<ProjectionBenchmark[]>(
        `${this.apiBaseUrl}/accounts/projection/benchmarks`,
      ),
    );
  }

  /** Freezes the year-end projection as the target of this year (of the next one in December). */
  saveProjectionBenchmark(investments: InvestmentValuation): Promise<ProjectionBenchmark> {
    return firstValueFrom(
      this.httpClient.post<ProjectionBenchmark>(
        `${this.apiBaseUrl}/accounts/projection/benchmarks`,
        {},
        { params: new HttpParams().set('investments', investments) },
      ),
    );
  }

  deleteProjectionBenchmark(year: number): Promise<void> {
    return firstValueFrom(
      this.httpClient.delete<void>(`${this.apiBaseUrl}/accounts/projection/benchmarks/${year}`),
    );
  }

  getReceivables(): Promise<Receivable[]> {
    return firstValueFrom(this.httpClient.get<Receivable[]>(`${this.apiBaseUrl}/receivables`));
  }

  createReceivable(model: ReceivableFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/receivables`, this.toReceivableBody(model)),
    );
  }

  updateReceivable(id: string, model: ReceivableFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(
        `${this.apiBaseUrl}/receivables/${id}`,
        this.toReceivableBody(model),
      ),
    );
  }

  closeReceivable(id: string, closedDate: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/receivables/${id}/close`, { closedDate }),
    );
  }

  reopenReceivable(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/receivables/${id}/reopen`, {}),
    );
  }

  deleteReceivable(id: string): Promise<void> {
    return firstValueFrom(this.httpClient.delete<void>(`${this.apiBaseUrl}/receivables/${id}`));
  }

  restoreReceivable(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/receivables/${id}/restore`, {}),
    );
  }

  getBudgets(): Promise<Budget[]> {
    return firstValueFrom(this.httpClient.get<Budget[]>(`${this.apiBaseUrl}/budgets`));
  }

  createBudget(model: BudgetFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/budgets`, this.toBudgetBody(model)),
    );
  }

  updateBudget(id: string, model: BudgetFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(`${this.apiBaseUrl}/budgets/${id}`, this.toBudgetBody(model)),
    );
  }

  deleteBudget(id: string): Promise<void> {
    return firstValueFrom(this.httpClient.delete<void>(`${this.apiBaseUrl}/budgets/${id}`));
  }

  restoreBudget(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/budgets/${id}/restore`, {}),
    );
  }

  importAmazonExport(data: AmazonExport): Promise<AmazonImportResult> {
    return firstValueFrom(
      this.httpClient.post<AmazonImportResult>(`${this.apiBaseUrl}/amazon/import`, data),
    );
  }

  getAmazonReconciliation(): Promise<AmazonReconciliation> {
    return firstValueFrom(
      this.httpClient.get<AmazonReconciliation>(`${this.apiBaseUrl}/amazon/reconciliation`),
    );
  }

  applyAmazonReconciliation(
    request: AmazonReconciliationRequest,
  ): Promise<AmazonReconciliationResult> {
    return firstValueFrom(
      this.httpClient.post<AmazonReconciliationResult>(
        `${this.apiBaseUrl}/amazon/reconciliation`,
        request,
      ),
    );
  }

  undoAmazonReconciliation(undo: AmazonReconciliationUndo): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/amazon/reconciliation/undo`, undo),
    );
  }

  private toBudgetBody(model: BudgetFormModel) {
    return {
      name: model.name.trim(),
      monthlyAmount: Number(model.monthlyAmount ?? 0),
      categoryIds: model.categoryIds,
    };
  }

  private toReceivableBody(model: ReceivableFormModel) {
    return {
      description: model.description.trim(),
      counterparty: model.counterparty.trim(),
      amount: Number(model.amount ?? 0),
      startDate: model.startDate,
      expectedCloseDate: model.expectedCloseDate || null,
    };
  }

  private toAccountBody(model: AccountFormModel) {
    return {
      name: model.name.trim(),
      accountTypeId: model.accountTypeId,
      balance: Number(model.balance ?? 0),
      investedAmount: model.investedAmount === null ? null : Number(model.investedAmount),
      balanceDate: model.balanceDate,
    };
  }

  getCategories(): Promise<PaymentCategory[]> {
    return firstValueFrom(this.httpClient.get<PaymentCategory[]>(`${this.apiBaseUrl}/categories`));
  }

  createCategory(model: PaymentCategoryFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/categories`, {
        name: model.name,
        code: model.code,
      }),
    );
  }

  updateCategory(id: string, model: PaymentCategoryFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(`${this.apiBaseUrl}/categories/${id}`, {
        name: model.name,
        code: model.code,
      }),
    );
  }

  deleteCategory(id: string): Promise<void> {
    return firstValueFrom(this.httpClient.delete<void>(`${this.apiBaseUrl}/categories/${id}`));
  }

  getPayments(query: PaymentQuery): Promise<PaginatedResponse<PaymentRow>> {
    let params = new HttpParams();

    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value));
      }
    }

    return firstValueFrom(
      this.httpClient.get<PaginatedResponse<PaymentRow>>(`${this.apiBaseUrl}/payments`, { params }),
    );
  }

  getIncomes(query: IncomeQuery): Promise<PaginatedResponse<IncomeRow>> {
    let params = new HttpParams();

    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value));
      }
    }

    return firstValueFrom(
      this.httpClient.get<PaginatedResponse<IncomeRow>>(`${this.apiBaseUrl}/incomes`, { params }),
    );
  }

  createPayment(model: PaymentFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/payments`, {
        description: model.description,
        paymentCategoryId: model.paymentCategoryId,
        forecastOccurrenceId: model.forecastOccurrenceId || null,
        amount: model.amount,
        date: model.date,
        isOneShot: model.isOneShot,
        createdBy: 'MoneyTracker.Frontend',
      }),
    );
  }

  createIncome(model: IncomeFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/incomes`, {
        description: model.description,
        forecastOccurrenceId: model.forecastOccurrenceId || null,
        amount: model.amount,
        date: model.date,
      }),
    );
  }

  updatePayment(id: string, model: PaymentFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(`${this.apiBaseUrl}/payments/${id}`, {
        description: model.description,
        paymentCategoryId: model.paymentCategoryId,
        amount: model.amount,
        date: model.date,
        isOneShot: model.isOneShot,
        modifiedBy: 'MoneyTracker.Frontend',
      }),
    );
  }

  updateIncome(id: string, model: IncomeFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(`${this.apiBaseUrl}/incomes/${id}`, {
        description: model.description,
        amount: model.amount,
        date: model.date,
      }),
    );
  }

  deletePayment(id: string, occurrenceAction?: OccurrenceDeleteAction): Promise<void> {
    const params = occurrenceAction
      ? new HttpParams().set('occurrenceAction', occurrenceAction)
      : undefined;
    return firstValueFrom(
      this.httpClient.delete<void>(`${this.apiBaseUrl}/payments/${id}`, { params }),
    );
  }

  deleteIncome(id: string, occurrenceAction?: OccurrenceDeleteAction): Promise<void> {
    const params = occurrenceAction
      ? new HttpParams().set('occurrenceAction', occurrenceAction)
      : undefined;
    return firstValueFrom(
      this.httpClient.delete<void>(`${this.apiBaseUrl}/incomes/${id}`, { params }),
    );
  }

  getForecastIncomeRows(startDate: string, endDate: string): Promise<ForecastIncomeRow[]> {
    const params = new HttpParams().set('startDate', startDate).set('endDate', endDate);
    return firstValueFrom(
      this.httpClient.get<ForecastIncomeRow[]>(`${this.apiBaseUrl}/forecast-incomes`, { params }),
    );
  }

  getForecastExpenseRows(startDate: string, endDate: string): Promise<ForecastExpenseRow[]> {
    const params = new HttpParams().set('startDate', startDate).set('endDate', endDate);
    return firstValueFrom(
      this.httpClient.get<ForecastExpenseRow[]>(`${this.apiBaseUrl}/forecast-expenses`, { params }),
    );
  }

  getForecastIncomeOccurrences(month: string): Promise<ForecastOccurrenceRow[]> {
    const params = new HttpParams().set('month', month);
    return firstValueFrom(
      this.httpClient.get<ForecastOccurrenceRow[]>(
        `${this.apiBaseUrl}/forecast-incomes/occurrences`,
        { params },
      ),
    );
  }

  getForecastExpenseOccurrences(month: string): Promise<ForecastOccurrenceRow[]> {
    const params = new HttpParams().set('month', month);
    return firstValueFrom(
      this.httpClient.get<ForecastOccurrenceRow[]>(
        `${this.apiBaseUrl}/forecast-expenses/occurrences`,
        { params },
      ),
    );
  }

  discardForecastIncomeOccurrence(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.delete<void>(`${this.apiBaseUrl}/forecast-incomes/occurrences/${id}`),
    );
  }

  discardForecastExpenseOccurrence(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.delete<void>(`${this.apiBaseUrl}/forecast-expenses/occurrences/${id}`),
    );
  }

  // ── Undo ── (the API requires a JSON body on POST, hence the empty object)

  restorePayment(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/payments/${id}/restore`, {}),
    );
  }

  restoreIncome(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(`${this.apiBaseUrl}/incomes/${id}/restore`, {}),
    );
  }

  restoreForecastIncomeDefinition(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(
        `${this.apiBaseUrl}/forecast-incomes/definitions/${id}/restore`,
        {},
      ),
    );
  }

  restoreForecastExpenseDefinition(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(
        `${this.apiBaseUrl}/forecast-expenses/definitions/${id}/restore`,
        {},
      ),
    );
  }

  reopenForecastIncomeOccurrence(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(
        `${this.apiBaseUrl}/forecast-incomes/occurrences/${id}/reopen`,
        {},
      ),
    );
  }

  reopenForecastExpenseOccurrence(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.post<void>(
        `${this.apiBaseUrl}/forecast-expenses/occurrences/${id}/reopen`,
        {},
      ),
    );
  }

  getForecastRecurrenceRuleTypes(): Promise<ForecastRecurrenceRuleTypeOption[]> {
    return firstValueFrom(
      this.httpClient.get<ForecastRecurrenceRuleTypeOption[]>(
        `${this.apiBaseUrl}/forecast-recurrence-rule-types`,
      ),
    );
  }

  getForecastIncomeDefinitions(): Promise<ForecastIncomeDefinition[]> {
    return firstValueFrom(
      this.httpClient.get<ForecastIncomeDefinition[]>(
        `${this.apiBaseUrl}/forecast-incomes/definitions`,
      ),
    );
  }

  getForecastExpenseDefinitions(): Promise<ForecastExpenseDefinition[]> {
    return firstValueFrom(
      this.httpClient.get<ForecastExpenseDefinition[]>(
        `${this.apiBaseUrl}/forecast-expenses/definitions`,
      ),
    );
  }

  createForecastIncomeDefinition(model: ForecastIncomeFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/forecast-incomes/definitions`, {
        forecastRecurrenceRuleTypeId: model.forecastRecurrenceRuleTypeId,
        description: model.description,
        amount: model.amount,
        recurrenceStart: model.recurrenceStart,
        recurrenceEnd: model.recurrenceEnd || null,
        interval: model.interval,
      }),
    );
  }

  createForecastExpenseDefinition(model: ForecastExpenseFormModel): Promise<string> {
    return firstValueFrom(
      this.httpClient.post<string>(`${this.apiBaseUrl}/forecast-expenses/definitions`, {
        forecastRecurrenceRuleTypeId: model.forecastRecurrenceRuleTypeId,
        description: model.description,
        amount: model.amount,
        recurrenceStart: model.recurrenceStart,
        recurrenceEnd: model.recurrenceEnd || null,
        interval: model.interval,
        paymentCategoryId: model.paymentCategoryId || null,
      }),
    );
  }

  updateForecastIncomeDefinition(id: string, model: ForecastIncomeFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(`${this.apiBaseUrl}/forecast-incomes/definitions/${id}`, {
        forecastRecurrenceRuleTypeId: model.forecastRecurrenceRuleTypeId,
        description: model.description,
        amount: model.amount,
        recurrenceStart: model.recurrenceStart,
        recurrenceEnd: model.recurrenceEnd || null,
        interval: model.interval,
      }),
    );
  }

  updateForecastExpenseDefinition(id: string, model: ForecastExpenseFormModel): Promise<void> {
    return firstValueFrom(
      this.httpClient.put<void>(`${this.apiBaseUrl}/forecast-expenses/definitions/${id}`, {
        forecastRecurrenceRuleTypeId: model.forecastRecurrenceRuleTypeId,
        description: model.description,
        amount: model.amount,
        recurrenceStart: model.recurrenceStart,
        recurrenceEnd: model.recurrenceEnd || null,
        interval: model.interval,
        paymentCategoryId: model.paymentCategoryId || null,
      }),
    );
  }

  deleteForecastIncomeDefinition(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.delete<void>(`${this.apiBaseUrl}/forecast-incomes/definitions/${id}`),
    );
  }

  deleteForecastExpenseDefinition(id: string): Promise<void> {
    return firstValueFrom(
      this.httpClient.delete<void>(`${this.apiBaseUrl}/forecast-expenses/definitions/${id}`),
    );
  }

  downloadImportTemplate(): Promise<Blob> {
    return firstValueFrom(
      this.httpClient.get(`${this.apiBaseUrl}/imports/transactions/template`, {
        responseType: 'blob',
      }),
    );
  }

  /** The Excel file and the options are sent as a multipart form. Nothing is saved. */
  previewTransactionImport(
    file: Blob,
    options: ImportOptions = {},
  ): Promise<TransactionImportPreview> {
    return firstValueFrom(
      this.httpClient.post<TransactionImportPreview>(
        `${this.apiBaseUrl}/imports/transactions/preview`,
        importForm(file, options),
      ),
    );
  }

  importTransactions(file: Blob, options: ImportOptions = {}): Promise<TransactionImportResult> {
    return firstValueFrom(
      this.httpClient.post<TransactionImportResult>(
        `${this.apiBaseUrl}/imports/transactions`,
        importForm(file, options),
      ),
    );
  }
}

/** `file` part plus an `options` JSON part with only the options that are set. */
function importForm(file: Blob, options: ImportOptions): FormData {
  const form = new FormData();
  form.append('file', file, file instanceof File ? file.name : 'import.xlsx');
  const set = Object.fromEntries(
    Object.entries(options).filter(
      ([, value]) =>
        value !== null && value !== undefined && !(Array.isArray(value) && !value.length),
    ),
  );
  if (Object.keys(set).length) form.append('options', JSON.stringify(set));
  return form;
}
