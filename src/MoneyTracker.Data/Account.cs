using MoneyTracker.Data.Base;
using System.ComponentModel.DataAnnotations;

namespace MoneyTracker.Data;

/// <summary>
/// A snapshot of an asset or liability (checking account, credit card, cash, receivable, investments)
/// at <see cref="BalanceDate"/>. Used for the current financial position; every non-investment account
/// is part of the starting point of the cash projection.
/// </summary>
public class Account : SoftDeleteEntity
{
    [MaxLength(100)]
    public required string Name { get; set; }

    public Guid AccountTypeId { get; set; }

    /// <summary>
    /// Balance at <see cref="BalanceDate"/>. For credit cards it is the amount owed (positive);
    /// for investments it is the current market value.
    /// </summary>
    public decimal Balance { get; set; }

    /// <summary>Total amount invested (cost basis). Only used by investment accounts.</summary>
    public decimal? InvestedAmount { get; set; }

    /// <summary>Date the balance refers to (end of day).</summary>
    public DateOnly BalanceDate { get; set; }


    public AccountType AccountType { get; set; } = null!;
}
