using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetAccountTypes;

public class GetAccountTypesQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<GetAccountTypesQuery, List<AccountTypeDto>>
{
    public async Task<List<AccountTypeDto>> Handle(GetAccountTypesQuery request, CancellationToken cancellationToken)
    {
        var types = await dbContext.AccountTypes
            .AsNoTracking()
            .OrderBy(t => t.OrderIndex)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);

        return types
            .Select(t => new AccountTypeDto
            {
                Id = t.Id,
                Name = t.Name,
                Code = t.Code,
                IsLiability = AccountType.IsLiability(t.Id),
                AllowsNegativeBalance = AccountType.AllowsNegativeBalance(t.Id),
                IsInvestment = AccountType.IsInvestment(t.Id)
            })
            .ToList();
    }
}
