using MoneyTracker.Data.Base;

namespace MoneyTracker.Data;

/// <summary>
/// Year target: the cash projection at the end of <see cref="Year"/>, frozen when it was saved
/// (usually at the start of the year) and used as a benchmark for the year-end projections.
/// One per year; saving again replaces it.
/// </summary>
public class ProjectionBenchmark : BaseEntity
{
    /// <summary>Year the target refers to. Unique.</summary>
    public int Year { get; set; }

    /// <summary>Last day of <see cref="Year"/>: the end date of the frozen projection.</summary>
    public DateOnly TargetDate { get; set; }

    /// <summary>Day the target was saved.</summary>
    public DateOnly SavedOn { get; set; }

    /// <summary>Most recent balance date the projection started from.</summary>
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
}
