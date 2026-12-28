namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.RestoreForecastExpenseDefinition;

/// <summary>
/// Reactivates a deleted forecast expense definition (undo of a delete) and brings back
/// the occurrences that the delete had cancelled.
/// </summary>
public sealed class RestoreForecastExpenseDefinitionCommand(Guid id)
{
    public Guid Id { get; } = id;
}
