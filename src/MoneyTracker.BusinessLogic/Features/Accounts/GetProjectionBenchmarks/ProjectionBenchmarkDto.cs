using MoneyTracker.Data;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;

/// <summary>Year target: the year-end projection frozen when it was saved.</summary>
public class ProjectionBenchmarkDto
{
    public int Year { get; set; }
    public DateOnly TargetDate { get; set; }
    public DateOnly SavedOn { get; set; }
    public DateOnly? ReferenceDate { get; set; }
    public decimal StartingBalance { get; set; }
    public decimal OpenReceivables { get; set; }
    public decimal Investments { get; set; }
    public bool InvestmentsAtInvestedAmount { get; set; }
    public decimal RecordedIncome { get; set; }
    public decimal RecordedExpenses { get; set; }
    public decimal PendingIncome { get; set; }
    public decimal PendingExpenses { get; set; }
    public decimal BudgetReserve { get; set; }
    public decimal ProjectedBalance { get; set; }

    internal static ProjectionBenchmarkDto From(ProjectionBenchmark b) => new()
    {
        Year = b.Year,
        TargetDate = b.TargetDate,
        SavedOn = b.SavedOn,
        ReferenceDate = b.ReferenceDate,
        StartingBalance = b.StartingBalance,
        OpenReceivables = b.OpenReceivables,
        Investments = b.Investments,
        InvestmentsAtInvestedAmount = b.InvestmentsAtInvestedAmount,
        RecordedIncome = b.RecordedIncome,
        RecordedExpenses = b.RecordedExpenses,
        PendingIncome = b.PendingIncome,
        PendingExpenses = b.PendingExpenses,
        BudgetReserve = b.BudgetReserve,
        ProjectedBalance = b.ProjectedBalance
    };
}
