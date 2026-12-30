namespace MoneyTracker.BusinessLogic.Features.Receivables.ReopenReceivable;

/// <summary>Marks a collected receivable as open again (undo of a close).</summary>
public class ReopenReceivableCommand(Guid receivableId)
{
    public Guid ReceivableId { get; } = receivableId;
}
