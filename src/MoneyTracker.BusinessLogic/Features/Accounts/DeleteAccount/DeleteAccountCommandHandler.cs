using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.DeleteAccount;

/// <summary>Soft-deletes an account, so the deletion can be undone.</summary>
public class DeleteAccountCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<DeleteAccountCommand>
{
    public async Task Handle(DeleteAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await dbContext.Accounts
            .FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("AccountNotFound", request.AccountId));

        account.IsDeleted = true;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
