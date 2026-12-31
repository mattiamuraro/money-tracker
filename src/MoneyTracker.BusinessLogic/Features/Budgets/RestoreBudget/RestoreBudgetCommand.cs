namespace MoneyTracker.BusinessLogic.Features.Budgets.RestoreBudget;

/// <summary>Restores a soft-deleted budget (undo of a delete).</summary>
public class RestoreBudgetCommand(Guid budgetId)
{
    public Guid BudgetId { get; } = budgetId;
}
