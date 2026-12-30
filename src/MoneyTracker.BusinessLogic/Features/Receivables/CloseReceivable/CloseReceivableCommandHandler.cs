using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Receivables.CloseReceivable;

public class CloseReceivableCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<CloseReceivableCommand>
{
    public async Task Handle(CloseReceivableCommand command, CancellationToken cancellationToken)
    {
        if (command.ClosedDate == default)
            throw new BadRequestException(LocalizedMessage.Of("ReceivableClosedDateRequired"));

        var receivable = await dbContext.Receivables
            .FirstOrDefaultAsync(r => r.Id == command.ReceivableId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ReceivableNotFound", command.ReceivableId));

        if (command.ClosedDate < receivable.StartDate)
            throw new BadRequestException(LocalizedMessage.Of("ReceivableClosedBeforeStart"));

        receivable.ClosedDate = command.ClosedDate;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
