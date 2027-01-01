namespace MoneyTracker.BusinessLogic.Features.Accounts.Shared;

/// <summary>
/// Fields shared by the create and update account commands.
/// </summary>
public abstract class AccountInput
{
    public string Name { get; set; } = string.Empty;
    public Guid AccountTypeId { get; set; }
    public decimal Balance { get; set; }
    public decimal? InvestedAmount { get; set; }
    public DateOnly BalanceDate { get; set; }
}
