using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Receivables.ReopenReceivable;

public class ReopenReceivableCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<ReopenReceivableCommand>
{
    public async Task Handle(ReopenReceivableCommand request, CancellationToken cancellationToken)
    {
        var receivable = await dbContext.Receivables
            .FirstOrDefaultAsync(r => r.Id == request.ReceivableId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ReceivableNotFound", request.ReceivableId));

        receivable.ClosedDate = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
