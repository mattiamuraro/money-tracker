namespace MoneyTracker.BusinessLogic.Features.ForecastIncomes.RestoreForecastIncomeDefinition;

/// <summary>
/// Reactivates a deleted forecast income definition (undo of a delete) and brings back
/// the occurrences that the delete had cancelled.
/// </summary>
public sealed class RestoreForecastIncomeDefinitionCommand(Guid id)
{
    public Guid Id { get; } = id;
}
