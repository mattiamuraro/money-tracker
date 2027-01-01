namespace MoneyTracker.BusinessLogic.Features.Amazon.GetAmazonReconciliation;

public class AmazonReconciliationDto
{
    /// <summary>Charges still to reconcile, oldest first.</summary>
    public List<AmazonChargeDto> Charges { get; set; } = [];

    /// <summary>Unlinked card payments with "Amazon" in the description, oldest first.</summary>
    public List<AmazonCardPaymentDto> Payments { get; set; } = [];

    /// <summary>Proposed charge-payment pairs.</summary>
    public List<AmazonMatchDto> Matches { get; set; } = [];
}

public class AmazonChargeDto
{
    public Guid Id { get; set; }
    public required string OrderNumber { get; set; }
    public DateOnly ChargeDate { get; set; }
    public decimal Amount { get; set; }
    public string? PaymentMethod { get; set; }
    public List<AmazonOrderItemDto> Items { get; set; } = [];

    /// <summary>Category chosen for the same or similar products in past reconciliations.</summary>
    public Guid? SuggestedCategoryId { get; set; }
}

public class AmazonOrderItemDto
{
    public required string Title { get; set; }
    public int Quantity { get; set; }
    public decimal? Price { get; set; }
}

public class AmazonCardPaymentDto
{
    public Guid Id { get; set; }
    public required string Description { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public Guid PaymentCategoryId { get; set; }
    public required string Category { get; set; }
}

public class AmazonMatchDto
{
    public Guid ChargeId { get; set; }
    public Guid PaymentId { get; set; }

    /// <summary>The charge or the payment had other candidates with the same amount.</summary>
    public bool IsUncertain { get; set; }
}
