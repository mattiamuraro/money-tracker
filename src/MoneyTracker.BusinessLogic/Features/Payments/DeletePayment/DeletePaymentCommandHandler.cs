using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Time;
using MoneyTracker.BusinessLogic.Features.Payments.DeletePayment.ExtensionMethods;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Payments.DeletePayment;

/// <summary>
/// Handler for DeletePaymentCommand. Implements soft delete.
/// </summary>
public class DeletePaymentCommandHandler(MoneyTrackerDbContext dbContext, TimeProvider timeProvider)
    : IHandler<DeletePaymentCommand>
{
    public async Task Handle(DeletePaymentCommand command, CancellationToken cancellationToken)
    {
        if (!command.OccurrenceAction.TryParseOccurrenceAction(out var parsedAction))
            throw new BadRequestException(LocalizedMessage.Of("InvalidOccurrenceAction"));

        var payment = await dbContext.Payments.FindAsync(
            new object[] { command.PaymentId }, cancellationToken: cancellationToken);
        if (payment == null)
            throw new EntityNotFoundException(LocalizedMessage.Of("PaymentNotFound", command.PaymentId));

        if (payment.ForecastOccurrenceId.HasValue)
        {
            var occurrence = await dbContext.ForecastOccurrences
                .FirstOrDefaultAsync(x => x.Id == payment.ForecastOccurrenceId.Value, cancellationToken);
            if (occurrence != null)
                ApplyOccurrenceAction(occurrence, parsedAction);
        }

        payment.IsDeleted = true;
        dbContext.Payments.Update(payment);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private void ApplyOccurrenceAction(ForecastOccurrence occurrence, ForecastOccurrenceDeleteAction action)
    {
        occurrence.ForecastOccurrenceStatusId = ResolveOccurrenceStatusId(occurrence.ExpectedDate, action);
        occurrence.ValidatedAt = null;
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
