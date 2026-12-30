using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.RestoreAccount;

/// <summary>Undoes a soft delete. Restoring an account that is not deleted is a no-op.</summary>
public class RestoreAccountCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<RestoreAccountCommand>
{
    public async Task Handle(RestoreAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await dbContext.Accounts
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("AccountNotFound", request.AccountId));

        if (!account.IsDeleted)
            return;

        account.IsDeleted = false;
        account.DeletedAt = null;
        account.DeletedBy = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
