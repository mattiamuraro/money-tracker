namespace MoneyTracker.BusinessLogic.Features.Accounts.DeleteAccount;

public class DeleteAccountCommand(Guid accountId)
{
    public Guid AccountId { get; } = accountId;
}
