namespace MoneyTracker.BusinessLogic.Features.Receivables.RestoreReceivable;

/// <summary>Restores a soft-deleted receivable (undo of a delete).</summary>
public class RestoreReceivableCommand(Guid receivableId)
{
    public Guid ReceivableId { get; } = receivableId;
}
