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
    public decimal? ProjectedBalance { get; set; }
    public bool EndsBeforeReference { get; set; }
    public bool ExceedsForecastWindow { get; set; }
}
