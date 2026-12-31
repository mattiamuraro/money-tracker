namespace MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;

/// <summary>Outcome of the reconciliation wizard, saved in one go.</summary>
public class ApplyAmazonReconciliationCommand
{
    /// <summary>Card payments to update, each optionally explained by an Amazon charge.</summary>
    public List<AmazonPaymentAssignment> Assignments { get; set; } = [];

    /// <summary>Charges the user chose not to reconcile (e.g. paid with a gift card).</summary>
    public List<Guid> IgnoredChargeIds { get; set; } = [];

    /// <summary>Rewrite the description of linked payments as "Amazon - product".</summary>
    public bool UpdateDescriptions { get; set; }
}

public class AmazonPaymentAssignment
{
    public Guid PaymentId { get; set; }

    /// <summary>Amazon charge that explains the payment; null to only change its category.</summary>
    public Guid? ChargeId { get; set; }

    /// <summary>New category; null keeps the current one.</summary>
    public Guid? CategoryId { get; set; }
}
