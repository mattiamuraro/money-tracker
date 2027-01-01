namespace MoneyTracker.Api.Endpoints.Amazon.Contracts;

/// <summary>Outcome of the Amazon reconciliation wizard.</summary>
public class AmazonReconciliationRequest
{
    public List<AmazonAssignmentRequest> Assignments { get; set; } = [];
    public List<Guid> IgnoredChargeIds { get; set; } = [];
    public bool UpdateDescriptions { get; set; }
}

public class AmazonAssignmentRequest
{
    public Guid PaymentId { get; set; }
    public Guid? ChargeId { get; set; }
    public Guid? CategoryId { get; set; }
}
