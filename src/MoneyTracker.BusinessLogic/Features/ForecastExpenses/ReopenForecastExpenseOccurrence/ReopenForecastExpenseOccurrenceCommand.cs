namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.ReopenForecastExpenseOccurrence;

/// <summary>
/// Moves a skipped forecast expense occurrence back to pending (undo of a discard).
/// </summary>
public class ReopenForecastExpenseOccurrenceCommand
{
    public Guid Id { get; set; }

    public ReopenForecastExpenseOccurrenceCommand(Guid id)
    {
        Id = id;
    }
}
