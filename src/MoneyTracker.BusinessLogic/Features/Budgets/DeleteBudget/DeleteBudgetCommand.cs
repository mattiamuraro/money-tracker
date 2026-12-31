namespace MoneyTracker.BusinessLogic.Features.Budgets.DeleteBudget;

public class DeleteBudgetCommand(Guid budgetId)
{
    public Guid BudgetId { get; } = budgetId;
}
