namespace MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;

/// <summary>
/// Projection at a date: starting balance (every non-investment account, at the reference date)
/// + transactions recorded after the reference date + pending forecasts up to the end date
/// + every open receivable + the current value of the investments - what is left of the monthly budgets.
/// </summary>
public class BalanceProjectionDto
{
    /// <summary>Last day of the projection (included).</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>Most recent balance date among the accounts; null when there are none.</summary>
    public DateOnly? ReferenceDate { get; set; }

    /// <summary>Oldest balance date among the accounts: when it differs from the reference date the start is approximate.</summary>
    public DateOnly? OldestBalanceDate { get; set; }

    public int AccountCount { get; set; }
    public decimal StartingBalance { get; set; }
    public decimal RecordedIncome { get; set; }
    public decimal RecordedExpenses { get; set; }

    /// <summary>Pending forecast incomes; beyond the generated window they are estimated from the recurring definitions.</summary>
    public decimal PendingIncome { get; set; }

    /// <summary>Pending forecast expenses; beyond the generated window they are estimated from the recurring definitions.</summary>
    public decimal PendingExpenses { get; set; }

    /// <summary>Every open receivable started by the end date, whatever its expected close date.</summary>
    public decimal OpenReceivables { get; set; }

    /// <summary>
    /// Investment accounts, kept as they are up to the end date: current market value, or invested capital
    /// when <see cref="InvestmentsAtInvestedAmount"/> (accounts without it fall back to the market value).
    /// </summary>
    public decimal Investments { get; set; }

    public bool InvestmentsAtInvestedAmount { get; set; }

    /// <summary>
    /// Part of the monthly budgets not yet eroded by the payments recorded in their categories
    /// (forecasts never erode it): the generic spending still expected up to the end date.
    /// </summary>
    public decimal BudgetReserve { get; set; }

    /// <summary>Contribution of each budget to <see cref="BudgetReserve"/>.</summary>
    public List<BudgetProjectionLineDto> Budgets { get; set; } = [];

    /// <summary>Null when there is no starting balance or the end date is before the reference date.</summary>
    public decimal? ProjectedBalance { get; set; }

    /// <summary>The end date is before the reference date: the balances already include it.</summary>
    public bool EndsBeforeReference { get; set; }

    /// <summary>The end date is after the generated forecast occurrences: later recurrences are estimated from the definitions.</summary>
    public bool ExceedsForecastWindow { get; set; }
}

public class BudgetProjectionLineDto
{
    public Guid BudgetId { get; set; }
    public required string Name { get; set; }

    /// <summary>Budget for the projected period (every month from the reference date to the end date, always whole months).</summary>
    public decimal Budgeted { get; set; }

    /// <summary>Payments recorded in the budget categories in those months, excluding the ones registered from a forecast.</summary>
    public decimal Consumed { get; set; }

    /// <summary>What is left, month by month never below zero: added to the projected expenses.</summary>
    public decimal Reserve { get; set; }
}
