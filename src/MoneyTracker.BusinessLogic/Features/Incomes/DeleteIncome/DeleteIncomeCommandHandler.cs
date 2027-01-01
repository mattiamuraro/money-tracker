using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Time;
using MoneyTracker.BusinessLogic.Features.Payments.DeletePayment.ExtensionMethods;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Incomes.DeleteIncome;

public class DeleteIncomeCommandHandler(MoneyTrackerDbContext dbContext, TimeProvider timeProvider)
    : IHandler<DeleteIncomeCommand>
{
    public async Task Handle(DeleteIncomeCommand request, CancellationToken cancellationToken)
    {
        if (!request.OccurrenceAction.TryParseOccurrenceAction(out var parsedAction))
            throw new BadRequestException(LocalizedMessage.Of("InvalidOccurrenceAction"));

        var income = await dbContext.Incomes.FindAsync(
            new object[] { request.IncomeId }, cancellationToken: cancellationToken);
        if (income == null)
            throw new EntityNotFoundException(LocalizedMessage.Of("IncomeNotFound", request.IncomeId));

        if (income.ForecastOccurrenceId.HasValue)
        {
            var occurrence = await dbContext.ForecastOccurrences
                .FirstOrDefaultAsync(x => x.Id == income.ForecastOccurrenceId.Value, cancellationToken);
            if (occurrence != null)
            {
                occurrence.ForecastOccurrenceStatusId = ResolveOccurrenceStatusId(occurrence.ExpectedDate, parsedAction);
                occurrence.ValidatedAt = null;
            }
        }

        income.IsDeleted = true;
        dbContext.Incomes.Update(income);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private Guid ResolveOccurrenceStatusId(DateOnly expectedDate, ForecastOccurrenceDeleteAction action) =>
        action switch
        {
            ForecastOccurrenceDeleteAction.Reopen => ForecastOccurrenceStatus.PendingId,
            ForecastOccurrenceDeleteAction.Skip => ForecastOccurrenceStatus.SkippedId,
            _ => expectedDate >= timeProvider.GetLocalToday()
                ? ForecastOccurrenceStatus.PendingId
                : ForecastOccurrenceStatus.SkippedId
        };
}
