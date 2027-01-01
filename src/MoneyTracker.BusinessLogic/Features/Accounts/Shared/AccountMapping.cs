using MoneyTracker.Data;

namespace MoneyTracker.BusinessLogic.Features.Accounts.Shared;

internal static class AccountMapping
{
    /// <summary>Copies the input on the entity, normalizing fields that do not apply to the account type.</summary>
    internal static void Apply(this Account account, AccountInput input)
    {
        var isInvestment = AccountType.IsInvestment(input.AccountTypeId);

        account.Name = input.Name.Trim();
        account.AccountTypeId = input.AccountTypeId;
        account.Balance = input.Balance;
        account.BalanceDate = input.BalanceDate;
        account.InvestedAmount = isInvestment ? input.InvestedAmount : null;
    }
}
