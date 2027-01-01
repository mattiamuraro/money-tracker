namespace MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;

/// <summary>Everything needed to undo a reconciliation: the payments as they were and the charges it touched.</summary>
public class AmazonReconciliationUndo
{
    public List<AmazonPaymentSnapshot> Payments { get; set; } = [];
    public List<Guid> LinkedChargeIds { get; set; } = [];
    public List<Guid> IgnoredChargeIds { get; set; } = [];
}

public class AmazonPaymentSnapshot
{
    public Guid PaymentId { get; set; }
    public Guid PaymentCategoryId { get; set; }
    public string Description { get; set; } = string.Empty;
}
