using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

using MoneyTracker.BusinessLogic.Common.Localization;
namespace MoneyTracker.BusinessLogic.Features.Payments.RestorePayment;

/// <summary>
/// Undoes a soft delete. When the payment recorded a forecast occurrence, the occurrence is confirmed again,
/// unless another transaction has recorded it in the meantime (conflict).
/// Restoring a payment that is not deleted is a no-op, so the operation is idempotent.
/// </summary>
public class RestorePaymentCommandHandler(MoneyTrackerDbContext dbContext, TimeProvider timeProvider)
    : IHandler<RestorePaymentCommand>
{
    public async Task Handle(RestorePaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await dbContext.Payments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == request.PaymentId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("PaymentNotFound", request.PaymentId));

        if (!payment.IsDeleted)
            return;

        if (payment.ForecastOccurrenceId is { } occurrenceId)
            await RelinkOccurrenceAsync(payment.Id, occurrenceId, cancellationToken);

        payment.IsDeleted = false;
        payment.DeletedAt = null;
        payment.DeletedBy = null;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task RelinkOccurrenceAsync(Guid paymentId, Guid occurrenceId, CancellationToken cancellationToken)
    {
        var occurrence = await dbContext.ForecastOccurrences
            .FirstOrDefaultAsync(x => x.Id == occurrenceId, cancellationToken);
        if (occurrence is null)
            return;

        // Query filters exclude soft-deleted rows: only live transactions count as "already recorded".
        var recordedElsewhere =
            await dbContext.Payments.AnyAsync(x => x.ForecastOccurrenceId == occurrenceId && x.Id != paymentId, cancellationToken)
            || await dbContext.Incomes.AnyAsync(x => x.ForecastOccurrenceId == occurrenceId, cancellationToken);
        if (recordedElsewhere)
            throw new ConflictException(LocalizedMessage.Of("PaymentForecastAlreadyRecorded"));

        if (occurrence.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.PendingId
            || occurrence.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.SkippedId)
        {
            occurrence.ForecastOccurrenceStatusId = ForecastOccurrenceStatus.ConfirmedId;
            occurrence.ValidatedAt = timeProvider.GetUtcNow().UtcDateTime;
        }
    }
}
