using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.DiscardForecastExpenseOccurrence;

public class DiscardForecastExpenseOccurrenceCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<DiscardForecastExpenseOccurrenceCommand>
{
    public async Task Handle(DiscardForecastExpenseOccurrenceCommand request, CancellationToken cancellationToken)
    {
        var occurrence = await dbContext.ForecastOccurrences
            .FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsIncome, cancellationToken);

        if (occurrence is null)
            throw new EntityNotFoundException(LocalizedMessage.Of("ForecastExpenseOccurrenceNotFound", request.Id));

        if (occurrence.ForecastOccurrenceStatusId != ForecastOccurrenceStatus.PendingId)
            throw new ConflictException(LocalizedMessage.Of("OnlyPendingOccurrencesCanBeDiscarded"));

        occurrence.ForecastOccurrenceStatusId = ForecastOccurrenceStatus.SkippedId;
        occurrence.ValidatedAt = null;

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
