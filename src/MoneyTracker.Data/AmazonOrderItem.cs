using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Data;

/// <summary>Product of an Amazon order.</summary>
public class AmazonOrderItem
{
    public Guid Id { get; set; }
    public Guid AmazonOrderId { get; set; }

    [MaxLength(300)]
    public required string Title { get; set; }

    public int Quantity { get; set; } = 1;

    /// <summary>Unit price when the order page shows it.</summary>
    public decimal? Price { get; set; }

    public AmazonOrder AmazonOrder { get; set; } = null!;
}
