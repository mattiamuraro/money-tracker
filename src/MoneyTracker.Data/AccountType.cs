using MoneyTracker.Data.Base;

namespace MoneyTracker.Data;

/// <summary>
/// Kind of asset or liability tracked in the net worth section (checking account, credit card, ...).
/// Receivables have their own entity (<see cref="Receivable"/>); id ...204 was the retired receivable type.
/// Seeded with fixed ids so business rules can reference them.
/// </summary>
public class AccountType : BaseContextEntity
{
    public static readonly Guid CheckingId = Guid.Parse("00000000-0000-0000-0000-000000000201");
    public static readonly Guid CreditCardId = Guid.Parse("00000000-0000-0000-0000-000000000202");
    public static readonly Guid CashId = Guid.Parse("00000000-0000-0000-0000-000000000203");
    public static readonly Guid InvestmentId = Guid.Parse("00000000-0000-0000-0000-000000000205");

    public const string Checking = "CHK";
    public const string CreditCard = "CARD";
    public const string Cash = "CASH";
    public const string Investment = "INV";

    /// <summary>Liabilities (credit cards) store the amount owed as a positive balance and reduce net worth.</summary>
    public static bool IsLiability(Guid accountTypeId) => accountTypeId == CreditCardId;

    /// <summary>Only checking accounts may go below zero (overdraft).</summary>
    public static bool AllowsNegativeBalance(Guid accountTypeId) => accountTypeId == CheckingId;

    /// <summary>
    /// Investments are not liquidity: they never enter the cash projection and carry both
    /// the invested amount and the current market value.
    /// </summary>
    public static bool IsInvestment(Guid accountTypeId) => accountTypeId == InvestmentId;
}
