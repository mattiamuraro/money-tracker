namespace MoneyTracker.BusinessLogic.Features.Receivables.DeleteReceivable;

public class DeleteReceivableCommand(Guid receivableId)
{
    public Guid ReceivableId { get; } = receivableId;
}
