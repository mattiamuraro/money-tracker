using MoneyTracker.BusinessLogic.Features.Budgets.Shared;

namespace MoneyTracker.BusinessLogic.Features.Budgets.UpdateBudget;

public class UpdateBudgetCommand : BudgetInput
{
    public Guid Id { get; set; }
}
