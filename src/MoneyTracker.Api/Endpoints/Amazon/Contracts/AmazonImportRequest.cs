namespace MoneyTracker.Api.Endpoints.Amazon.Contracts;

/// <summary>JSON produced by the Amazon export bookmarklet.</summary>
public class AmazonImportRequest
{
    /// <summary>Format version written by the bookmarklet.</summary>
    public int Version { get; set; } = 1;

    public List<AmazonImportOrderRequest> Orders { get; set; } = [];
    public List<AmazonImportChargeRequest> Charges { get; set; } = [];
}

public class AmazonImportOrderRequest
{
    public string OrderNumber { get; set; } = string.Empty;
    public List<AmazonImportItemRequest> Items { get; set; } = [];
}

public class AmazonImportItemRequest
{
    public string Title { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public decimal? Price { get; set; }
}

public class AmazonImportChargeRequest
{
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary><c>YYYY-MM-DD</c></summary>
    public DateOnly Date { get; set; }

    /// <summary>Positive for a charge, negative for a refund (refunds are skipped).</summary>
    public decimal Amount { get; set; }

    public string? PaymentMethod { get; set; }
}
