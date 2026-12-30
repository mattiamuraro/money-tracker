namespace MoneyTracker.BusinessLogic.Features.Receivables.Shared;

/// <summary>Fields shared by the create and update receivable commands.</summary>
public abstract class ReceivableInput
{
    /// <summary>Causale.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Provenienza: who owes the money.</summary>
    public string Counterparty { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? ExpectedCloseDate { get; set; }
}
