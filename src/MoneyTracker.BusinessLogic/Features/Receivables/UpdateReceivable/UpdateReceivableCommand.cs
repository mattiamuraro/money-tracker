using MoneyTracker.BusinessLogic.Features.Receivables.Shared;

namespace MoneyTracker.BusinessLogic.Features.Receivables.UpdateReceivable;

public class UpdateReceivableCommand : ReceivableInput
{
    public Guid Id { get; set; }
}
