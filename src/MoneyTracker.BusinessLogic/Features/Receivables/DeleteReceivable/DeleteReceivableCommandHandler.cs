using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Receivables.DeleteReceivable;

/// <summary>Soft-deletes a receivable, so the deletion can be undone.</summary>
public class DeleteReceivableCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<DeleteReceivableCommand>
{
    public async Task Handle(DeleteReceivableCommand request, CancellationToken cancellationToken)
    {
        var receivable = await dbContext.Receivables
            .FirstOrDefaultAsync(r => r.Id == request.ReceivableId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ReceivableNotFound", request.ReceivableId));

        receivable.IsDeleted = true;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
