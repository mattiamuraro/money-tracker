namespace MoneyTracker.Api.Endpoints.Receivables.Contracts;

public class CloseReceivableRequest
{
    public DateOnly ClosedDate { get; set; }
}
