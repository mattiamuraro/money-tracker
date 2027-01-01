namespace MoneyTracker.BusinessLogic.Features.ForecastIncomes.ReopenForecastIncomeOccurrence;

/// <summary>
/// Moves a skipped forecast income occurrence back to pending (undo of a discard).
/// </summary>
public class ReopenForecastIncomeOccurrenceCommand
{
    public Guid Id { get; set; }

    public ReopenForecastIncomeOccurrenceCommand(Guid id)
    {
        Id = id;
    }
}
