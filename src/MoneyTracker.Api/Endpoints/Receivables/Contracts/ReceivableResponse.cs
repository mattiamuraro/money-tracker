namespace MoneyTracker.Api.Endpoints.Receivables.Contracts;

public class ReceivableResponse
{
    public Guid Id { get; set; }
    public required string Description { get; set; }
    public required string Counterparty { get; set; }
    public decimal Amount { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? ExpectedCloseDate { get; set; }
    public DateOnly? ClosedDate { get; set; }
    public DateTime ModifiedAt { get; set; }
}
