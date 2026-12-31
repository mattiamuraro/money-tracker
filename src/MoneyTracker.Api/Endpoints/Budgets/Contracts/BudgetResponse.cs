namespace MoneyTracker.Api.Endpoints.Budgets.Contracts;

public class BudgetResponse
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public decimal MonthlyAmount { get; set; }
    public List<BudgetCategoryResponse> Categories { get; set; } = [];

    /// <summary>First day of the month the consumption refers to (the current month).</summary>
    public DateOnly Month { get; set; }

    public decimal Spent { get; set; }
    public decimal Planned { get; set; }
    public decimal Remaining { get; set; }
    public DateTime ModifiedAt { get; set; }
}

public class BudgetCategoryResponse
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
}
