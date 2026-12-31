namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

public class BalanceProjectionResponse
{
    public DateOnly EndDate { get; set; }
    public DateOnly? ReferenceDate { get; set; }
    public DateOnly? OldestBalanceDate { get; set; }
    public int AccountCount { get; set; }
    public decimal StartingBalance { get; set; }
    public decimal RecordedIncome { get; set; }
    public decimal RecordedExpenses { get; set; }
    public decimal PendingIncome { get; set; }
    public decimal PendingExpenses { get; set; }
    public decimal OpenReceivables { get; set; }

    /// <summary>Investment accounts at their current market value or at the invested capital.</summary>
    public decimal Investments { get; set; }

    /// <summary><c>market</c> or <c>invested</c>: how <see cref="Investments"/> was valued.</summary>
    public required string InvestmentValuation { get; set; }

    /// <summary>What is left of the monthly budgets: generic spending still expected.</summary>
    public decimal BudgetReserve { get; set; }

    public List<BudgetProjectionLineResponse> Budgets { get; set; } = [];
    public decimal? ProjectedBalance { get; set; }
    public bool EndsBeforeReference { get; set; }
    public bool ExceedsForecastWindow { get; set; }
}

public class BudgetProjectionLineResponse
{
    public Guid BudgetId { get; set; }
    public required string Name { get; set; }
    public decimal Budgeted { get; set; }
    public decimal Consumed { get; set; }
    public decimal Reserve { get; set; }
}
