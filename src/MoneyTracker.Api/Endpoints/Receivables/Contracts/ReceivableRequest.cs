using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Api.Endpoints.Receivables.Contracts;

/// <summary>Request DTO for creating or updating a receivable.</summary>
public class ReceivableRequest
{
    /// <summary>Causale.</summary>
    [Required]
    [MaxLength(100)]
    public required string Description { get; set; }

    /// <summary>Provenienza: who owes the money.</summary>
    [Required]
    [MaxLength(100)]
    public required string Counterparty { get; set; }

    public decimal Amount { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly? ExpectedCloseDate { get; set; }
}
