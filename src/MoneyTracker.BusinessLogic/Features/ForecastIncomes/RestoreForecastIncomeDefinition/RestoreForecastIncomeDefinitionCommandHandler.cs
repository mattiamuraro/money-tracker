using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Forecasts.SynchronizeForecastOccurrences;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.ForecastIncomes.RestoreForecastIncomeDefinition;

public class RestoreForecastIncomeDefinitionCommandHandler(
    MoneyTrackerDbContext dbContext,
    IHandler<SynchronizeForecastOccurrencesCommand> synchronizeHandler)
    : IHandler<RestoreForecastIncomeDefinitionCommand>
{
    public async Task Handle(RestoreForecastIncomeDefinitionCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = await dbContext.ForecastIncomes
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ForecastIncomeNotFound", request.Id));

        if (definition.IsActive)
            return;

        definition.IsActive = true;

        // The delete cancelled the pending occurrences: put them back to pending and let the
        // synchronization re-cancel the ones that are no longer expected by the recurrence.
        var cancelled = await dbContext.ForecastOccurrences
            .Where(x => x.ForecastDefinitionId == request.Id
                && x.IsIncome == true
                && x.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.CancelledId)
            .ToListAsync(cancellationToken);

        foreach (var occurrence in cancelled)
        {
            occurrence.ForecastOccurrenceStatusId = ForecastOccurrenceStatus.PendingId;
            occurrence.ValidatedAt = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await synchronizeHandler.Handle(new SynchronizeForecastOccurrencesCommand(), cancellationToken);
    }
}
