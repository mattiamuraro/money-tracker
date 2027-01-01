using MoneyTracker.Data.Base;
using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Data;

/// <summary>
/// Amazon order read from the user's Amazon account by the export bookmarklet. It only serves to
/// explain the card charges (which say just "Amazon") with the products that were bought.
/// </summary>
public class AmazonOrder : BaseEntity
{
    /// <summary>Amazon order number, e.g. <c>402-1234567-1234567</c>. Unique.</summary>
    [MaxLength(40)]
    public required string OrderNumber { get; set; }

    public ICollection<AmazonOrderItem> Items { get; set; } = new List<AmazonOrderItem>();
    public ICollection<AmazonCharge> Charges { get; set; } = new List<AmazonCharge>();
}
