export interface BudgetCategory {
  id: string;
  name: string;
}

/** Monthly envelope eroded by the spending of its categories. */
export interface Budget {
  id: string;
  name: string;
  monthlyAmount: number;
  categories: BudgetCategory[];
  /** `YYYY-MM-DD`, first day of the month the consumption refers to. */
  month: string;
  /** Payments recorded this month in the budget categories, excluding the ones registered from a forecast. */
  spent: number;
  /** Monthly amount minus spent; negative when exceeded. Forecasts never erode it. */
  remaining: number;
  modifiedAt?: string;
}

export interface BudgetFormModel {
  name: string;
  monthlyAmount: number | null;
  categoryIds: string[];
}

/** Contribution of a budget to a balance projection. */
export interface BudgetProjectionLine {
  budgetId: string;
  name: string;
  budgeted: number;
  consumed: number;
  reserve: number;
}
