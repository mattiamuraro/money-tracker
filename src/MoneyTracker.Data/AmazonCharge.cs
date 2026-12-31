using MoneyTracker.Data.Base;
using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Data;

/// <summary>
/// Real charge made by Amazon on a payment card, as listed in the Amazon "Transactions" page.
/// An order shipped in several parcels has several charges. Once reconciled it is linked to the
/// payment recorded from the card statement.
/// </summary>
public class AmazonCharge : BaseEntity
{
    public Guid AmazonOrderId { get; set; }

    public DateOnly ChargeDate { get; set; }

    /// <summary>Charged amount, always positive (refunds are not stored).</summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// 1 for the first charge of an order with this date and amount, 2 for an identical second one, ...
    /// Part of the key that recognises charges already imported.
    /// </summary>
    public int Sequence { get; set; } = 1;

    /// <summary>Payment method as shown by Amazon, e.g. "Visa ****1234".</summary>
    [MaxLength(60)]
    public string? PaymentMethod { get; set; }

    /// <summary>Payment recorded from the card statement that this charge explains.</summary>
    public Guid? PaymentId { get; set; }

    /// <summary>Charge the user chose not to reconcile (e.g. paid with a gift card).</summary>
    public bool IsIgnored { get; set; }

    public DateTime? ReconciledAt { get; set; }

    public AmazonOrder AmazonOrder { get; set; } = null!;
    public Payment? Payment { get; set; }
}
