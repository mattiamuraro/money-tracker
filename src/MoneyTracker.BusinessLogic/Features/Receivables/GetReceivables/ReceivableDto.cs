namespace MoneyTracker.BusinessLogic.Features.Receivables.GetReceivables;

public class ReceivableDto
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
