using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Payments.CreatePayment;

/// <summary>
/// Handler for the CreatePaymentCommand
/// </summary>
public class CreatePaymentCommandHandler(
    IValidator<CreatePaymentCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<CreatePaymentCommand, Guid>
{
    public async Task<Guid> Handle(CreatePaymentCommand request, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
            throw new FluentValidation.ValidationException(validationResult.Errors);

        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey;

        if (idempotencyKey != null
            && await FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken) is { } existing)
            return ResolveReplay(existing, request);

        var occurrence = request.ForecastOccurrenceId.HasValue
            ? await dbContext.ForecastOccurrences.FirstOrDefaultAsync(
                x => x.Id == request.ForecastOccurrenceId.Value && !x.IsIncome,
                cancellationToken)
            : null;

        if (request.ForecastOccurrenceId.HasValue)
        {
            if (occurrence == null)
                throw new EntityNotFoundException(LocalizedMessage.Of("ForecastOccurrenceNotFound", request.ForecastOccurrenceId.Value));
            if (occurrence.ForecastOccurrenceStatusId != ForecastOccurrenceStatus.PendingId)
                throw new BadRequestException(LocalizedMessage.Of("ForecastOccurrenceNotPending", request.ForecastOccurrenceId.Value));
        }

        var category = await dbContext.PaymentCategories.FindAsync(
            new object[] { request.PaymentCategoryId }, cancellationToken: cancellationToken);
        if (category == null)
            throw new EntityNotFoundException(LocalizedMessage.Of("PaymentCategoryIdNotFound", request.PaymentCategoryId));

        var description = request.Description.Trim();

        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            Description = description,
            DescriptionNormalized = description.ToUpperInvariant(),
            PaymentCategoryId = request.PaymentCategoryId,
            ForecastOccurrenceId = request.ForecastOccurrenceId,
            Amount = request.Amount,
            Date = request.Date,
            IsOneShot = request.IsOneShot,
            IdempotencyKey = idempotencyKey
        };

        if (occurrence != null)
        {
            occurrence.ForecastOccurrenceStatusId = ForecastOccurrenceStatus.ConfirmedId;
            occurrence.ValidatedAt = DateTime.UtcNow;
        }

        dbContext.Payments.Add(payment);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (idempotencyKey != null)
        {
            // A concurrent request with the same key won the race (unique index violation).
            var winner = await FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
            if (winner is null)
                throw;

            return ResolveReplay(winner, request);
        }

        return payment.Id;
    }

    private Task<Payment?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        dbContext.Payments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.IdempotencyKey == idempotencyKey, cancellationToken);

    private static Guid ResolveReplay(Payment existing, CreatePaymentCommand request)
    {
        if (existing.IsDeleted)
            throw new ConflictException(
                LocalizedMessage.Of("IdempotencyKeyUsedByDeletedPayment"),
                entityName: nameof(Payment),
                entityId: existing.Id.ToString());

        var samePayload = string.Equals(existing.Description.Trim(), request.Description.Trim(), StringComparison.Ordinal)
            && existing.PaymentCategoryId == request.PaymentCategoryId
            && existing.Amount == request.Amount
            && existing.Date == request.Date
            && existing.IsOneShot == request.IsOneShot
            && existing.ForecastOccurrenceId == request.ForecastOccurrenceId;

        if (!samePayload)
            throw new ConflictException(
                LocalizedMessage.Of("IdempotencyKeyPayloadMismatch"),
                entityName: nameof(Payment),
                entityId: existing.Id.ToString());

        return existing.Id;
    }
}
