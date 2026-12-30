using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetAccounts;

public class GetAccountsQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<GetAccountsQuery, List<AccountDto>>
{
    public async Task<List<AccountDto>> Handle(GetAccountsQuery request, CancellationToken cancellationToken)
    {
        var accounts = await dbContext.Accounts
            .AsNoTracking()
            .OrderBy(a => a.AccountType.OrderIndex)
            .ThenBy(a => a.Name)
            .ThenBy(a => a.Id)
            .Select(a => new AccountDto
            {
                Id = a.Id,
                Name = a.Name,
                AccountTypeId = a.AccountTypeId,
                AccountTypeCode = a.AccountType.Code,
                Balance = a.Balance,
                InvestedAmount = a.InvestedAmount,
                BalanceDate = a.BalanceDate,
                ModifiedAt = a.ModifiedAt
            })
            .ToListAsync(cancellationToken);

        foreach (var account in accounts)
            account.IsLiability = AccountType.IsLiability(account.AccountTypeId);

        return accounts;
    }
}
