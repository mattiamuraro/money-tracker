namespace MoneyTracker.BusinessLogic.Features.Budgets.Shared;

/// <summary>Fields shared by the create and update budget commands.</summary>
public abstract class BudgetInput
{
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyAmount { get; set; }

    /// <summary>Payment categories whose spending erodes the budget.</summary>
    public List<Guid> CategoryIds { get; set; } = [];
}
