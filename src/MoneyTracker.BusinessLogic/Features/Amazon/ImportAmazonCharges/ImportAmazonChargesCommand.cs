namespace MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;

/// <summary>
/// Data produced by the Amazon export bookmarklet: the charges of the "Transactions" page and the
/// products of their orders. Importing it again, also partly overlapping, adds only what is new.
/// </summary>
public class ImportAmazonChargesCommand
{
    public List<AmazonOrderInput> Orders { get; set; } = [];
    public List<AmazonChargeInput> Charges { get; set; } = [];
}

public class AmazonOrderInput
{
    public string OrderNumber { get; set; } = string.Empty;
    public List<AmazonOrderItemInput> Items { get; set; } = [];
}

public class AmazonOrderItemInput
{
    public string Title { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public decimal? Price { get; set; }
}

public class AmazonChargeInput
{
    public string OrderNumber { get; set; } = string.Empty;
    public DateOnly Date { get; set; }

    /// <summary>Positive for a charge; negative (refund) charges are skipped.</summary>
    public decimal Amount { get; set; }

    public string? PaymentMethod { get; set; }
}
