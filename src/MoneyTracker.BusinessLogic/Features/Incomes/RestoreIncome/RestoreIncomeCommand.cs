namespace MoneyTracker.BusinessLogic.Features.Incomes.RestoreIncome;

/// <summary>
/// Restores a soft-deleted income (undo of a delete).
/// </summary>
public class RestoreIncomeCommand
{
    public Guid IncomeId { get; set; }

    public RestoreIncomeCommand(Guid incomeId)
    {
        IncomeId = incomeId;
    }
}
