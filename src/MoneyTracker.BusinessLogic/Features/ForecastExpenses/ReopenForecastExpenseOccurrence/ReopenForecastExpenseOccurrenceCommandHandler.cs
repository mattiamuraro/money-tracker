using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

using MoneyTracker.BusinessLogic.Common.Localization;
namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.ReopenForecastExpenseOccurrence;

public class ReopenForecastExpenseOccurrenceCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<ReopenForecastExpenseOccurrenceCommand>
{
    public async Task Handle(ReopenForecastExpenseOccurrenceCommand request, CancellationToken cancellationToken)
    {
        var occurrence = await dbContext.ForecastOccurrences
            .FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsIncome, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ForecastExpenseOccurrenceNotFound", request.Id));

        if (occurrence.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.PendingId)
            return;

        if (occurrence.ForecastOccurrenceStatusId != ForecastOccurrenceStatus.SkippedId)
            throw new ConflictException(LocalizedMessage.Of("OnlySkippedOccurrencesCanBeReopened"));

        var definitionIsActive = await dbContext.ForecastExpenses
            .AnyAsync(x => x.Id == occurrence.ForecastDefinitionId && x.IsActive, cancellationToken);
        if (!definitionIsActive)
            throw new ConflictException(LocalizedMessage.Of("OccurrenceDefinitionDeleted"));

        occurrence.ForecastOccurrenceStatusId = ForecastOccurrenceStatus.PendingId;
        occurrence.ValidatedAt = null;

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
