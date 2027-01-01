using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Receivables.RestoreReceivable;

/// <summary>Undoes a soft delete. Restoring a receivable that is not deleted is a no-op.</summary>
public class RestoreReceivableCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<RestoreReceivableCommand>
{
    public async Task Handle(RestoreReceivableCommand request, CancellationToken cancellationToken)
    {
        var receivable = await dbContext.Receivables
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == request.ReceivableId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ReceivableNotFound", request.ReceivableId));

        if (!receivable.IsDeleted)
            return;

        receivable.IsDeleted = false;
        receivable.DeletedAt = null;
        receivable.DeletedBy = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
