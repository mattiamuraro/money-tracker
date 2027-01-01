namespace MoneyTracker.BusinessLogic.Features.Accounts.RestoreAccount;

/// <summary>Restores a soft-deleted account (undo of a delete).</summary>
public class RestoreAccountCommand(Guid accountId)
{
    public Guid AccountId { get; } = accountId;
}
