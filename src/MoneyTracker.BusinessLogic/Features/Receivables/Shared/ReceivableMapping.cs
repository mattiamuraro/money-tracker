using MoneyTracker.Data;

namespace MoneyTracker.BusinessLogic.Features.Receivables.Shared;

internal static class ReceivableMapping
{
    internal static void Apply(this Receivable receivable, ReceivableInput input)
    {
        receivable.Description = input.Description.Trim();
        receivable.Counterparty = input.Counterparty.Trim();
        receivable.Amount = input.Amount;
        receivable.StartDate = input.StartDate;
        receivable.ExpectedCloseDate = input.ExpectedCloseDate;
    }
}
