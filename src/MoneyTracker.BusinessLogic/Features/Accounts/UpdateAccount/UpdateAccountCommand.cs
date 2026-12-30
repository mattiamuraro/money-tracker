using MoneyTracker.BusinessLogic.Features.Accounts.Shared;

namespace MoneyTracker.BusinessLogic.Features.Accounts.UpdateAccount;

public class UpdateAccountCommand : AccountInput
{
    public Guid Id { get; set; }
}
