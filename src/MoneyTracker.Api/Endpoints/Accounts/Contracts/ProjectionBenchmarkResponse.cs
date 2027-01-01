namespace MoneyTracker.Api.Endpoints.Accounts.Contracts;

/// <summary>Year target: the year-end projection frozen when it was saved.</summary>
public class ProjectionBenchmarkResponse
{
    public int Year { get; set; }
    public DateOnly TargetDate { get; set; }
    public DateOnly SavedOn { get; set; }
    public DateOnly? ReferenceDate { get; set; }
    public decimal StartingBalance { get; set; }
    public decimal OpenReceivables { get; set; }
    public decimal Investments { get; set; }

    /// <summary><c>market</c> or <c>invested</c>: how <see cref="Investments"/> was valued.</summary>
    public required string InvestmentValuation { get; set; }

    public decimal RecordedIncome { get; set; }
    public decimal RecordedExpenses { get; set; }
    public decimal PendingIncome { get; set; }
    public decimal PendingExpenses { get; set; }
    public decimal BudgetReserve { get; set; }
    public decimal ProjectedBalance { get; set; }
}
