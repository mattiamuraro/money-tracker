namespace MoneyTracker.BusinessLogic.Features.Receivables.CloseReceivable;

/// <summary>Marks a receivable as collected on <see cref="ClosedDate"/>.</summary>
public class CloseReceivableCommand
{
    public Guid ReceivableId { get; set; }
    public DateOnly ClosedDate { get; set; }
}
