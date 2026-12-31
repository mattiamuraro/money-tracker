namespace MoneyTracker.BusinessLogic.Features.Budgets.GetBudgets;

public class BudgetDto
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public decimal MonthlyAmount { get; set; }
    public List<BudgetCategoryDto> Categories { get; set; } = [];

    /// <summary>First day of the month the consumption refers to (the current month).</summary>
    public DateOnly Month { get; set; }

    /// <summary>Payments recorded this month in the budget categories.</summary>
    public decimal Spent { get; set; }

    /// <summary>Pending forecast expenses of the budget categories from today to the end of the month.</summary>
    public decimal Planned { get; set; }

    /// <summary>Budget minus spent and planned; negative when the budget is exceeded.</summary>
    public decimal Remaining { get; set; }

    public DateTime ModifiedAt { get; set; }
}

public class BudgetCategoryDto
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
}
