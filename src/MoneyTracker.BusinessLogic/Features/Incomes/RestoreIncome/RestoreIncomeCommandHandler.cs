using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

using MoneyTracker.BusinessLogic.Common.Localization;
namespace MoneyTracker.BusinessLogic.Features.Incomes.RestoreIncome;

/// <summary>
/// Undoes a soft delete. When the income recorded a forecast occurrence, the occurrence is confirmed again,
/// unless another transaction has recorded it in the meantime (conflict).
/// Restoring a income that is not deleted is a no-op, so the operation is idempotent.
/// </summary>
public class RestoreIncomeCommandHandler(MoneyTrackerDbContext dbContext, TimeProvider timeProvider)
    : IHandler<RestoreIncomeCommand>
{
    public async Task Handle(RestoreIncomeCommand request, CancellationToken cancellationToken)
    {
        var income = await dbContext.Incomes
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == request.IncomeId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("IncomeNotFound", request.IncomeId));

        if (!income.IsDeleted)
            return;

        if (income.ForecastOccurrenceId is { } occurrenceId)
            await RelinkOccurrenceAsync(income.Id, occurrenceId, cancellationToken);

        income.IsDeleted = false;
        income.DeletedAt = null;
        income.DeletedBy = null;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task RelinkOccurrenceAsync(Guid incomeId, Guid occurrenceId, CancellationToken cancellationToken)
    {
        var occurrence = await dbContext.ForecastOccurrences
            .FirstOrDefaultAsync(x => x.Id == occurrenceId, cancellationToken);
        if (occurrence is null)
            return;

        // Query filters exclude soft-deleted rows: only live transactions count as "already recorded".
        var recordedElsewhere =
            await dbContext.Incomes.AnyAsync(x => x.ForecastOccurrenceId == occurrenceId && x.Id != incomeId, cancellationToken)
            || await dbContext.Payments.AnyAsync(x => x.ForecastOccurrenceId == occurrenceId, cancellationToken);
        if (recordedElsewhere)
            throw new ConflictException(LocalizedMessage.Of("IncomeForecastAlreadyRecorded"));

        if (occurrence.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.PendingId
            || occurrence.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.SkippedId)
        {
            occurrence.ForecastOccurrenceStatusId = ForecastOccurrenceStatus.ConfirmedId;
            occurrence.ValidatedAt = timeProvider.GetUtcNow().UtcDateTime;
        }
    }
}
