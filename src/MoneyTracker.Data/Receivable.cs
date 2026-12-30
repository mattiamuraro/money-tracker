using MoneyTracker.Data.Base;
using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Data;

/// <summary>
/// Money owed to the user (a loan to a friend, a refund, a deposit...).
/// Open receivables count in the net worth; the expected close date feeds the cash projection.
/// </summary>
public class Receivable : SoftDeleteEntity
{
    /// <summary>Reason of the receivable (causale).</summary>
    [MaxLength(100)]
    public required string Description { get; set; }

    /// <summary>Who owes the money (provenienza).</summary>
    [MaxLength(100)]
    public required string Counterparty { get; set; }

    public decimal Amount { get; set; }

    public DateOnly StartDate { get; set; }

    /// <summary>When the money is expected back; null when unknown.</summary>
    public DateOnly? ExpectedCloseDate { get; set; }

    /// <summary>When the money was actually collected; null while the receivable is open.</summary>
    public DateOnly? ClosedDate { get; set; }
}
