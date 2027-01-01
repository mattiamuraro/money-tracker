import { BudgetProjectionLine } from '../forecasts/budgets/budget.models';

/** Codes of the seeded account types (see AccountType on the API). */
export type AccountTypeCode = 'CHK' | 'CARD' | 'CASH' | 'INV';

export interface AccountType {
  id: string;
  name: string;
  code: AccountTypeCode;
  isLiability: boolean;
  allowsNegativeBalance: boolean;
  isInvestment: boolean;
}

export interface Account {
  id: string;
  name: string;
  accountTypeId: string;
  accountTypeCode: AccountTypeCode;
  /** Amount owed for credit cards, current market value for investments. */
  balance: number;
  investedAmount?: number | null;
  /** `YYYY-MM-DD`: the balance is the one at the end of this day. */
  balanceDate: string;
  isLiability: boolean;
  modifiedAt?: string;
}

export interface AccountFormModel {
  name: string;
  accountTypeId: string;
  balance: number | null;
  investedAmount: number | null;
  balanceDate: string;
}

/** How investments count in the net worth: what was put in, or what it is worth today. */
export type InvestmentValuation = 'invested' | 'market';

export interface BalanceProjection {
  endDate: string;
  referenceDate: string | null;
  oldestBalanceDate: string | null;
  accountCount: number;
  startingBalance: number;
  recordedIncome: number;
  recordedExpenses: number;
  pendingIncome: number;
  pendingExpenses: number;
  /** Every open receivable, whatever its expected close date. */
  openReceivables: number;
  /** Investment accounts, valued as `investmentValuation` says. */
  investments: number;
  investmentValuation: InvestmentValuation;
  /** What is left of the monthly budgets: generic spending still expected. */
  budgetReserve: number;
  budgets: BudgetProjectionLine[];
  projectedBalance: number | null;
  endsBeforeReference: boolean;
  exceedsForecastWindow: boolean;
}

/** Year target: the year-end projection frozen when it was saved, used as a benchmark. */
export interface ProjectionBenchmark {
  year: number;
  /** `YYYY-MM-DD`, 31 December of `year`. */
  targetDate: string;
  /** `YYYY-MM-DD`. */
  savedOn: string;
  referenceDate: string | null;
  startingBalance: number;
  openReceivables: number;
  investments: number;
  investmentValuation: InvestmentValuation;
  recordedIncome: number;
  recordedExpenses: number;
  pendingIncome: number;
  pendingExpenses: number;
  budgetReserve: number;
  projectedBalance: number;
}

/** Second projection horizon shown next to the month end. */
export type HorizonPreset = 'yearEnd' | 'months6' | 'months12' | 'nextYearEnd' | 'custom';

export interface ProjectionHorizon {
  preset: HorizonPreset;
  /** `YYYY-MM-DD`, used when `preset` is `custom`. */
  customDate: string;
}
