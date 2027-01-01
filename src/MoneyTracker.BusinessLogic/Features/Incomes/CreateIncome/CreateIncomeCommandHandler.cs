using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Incomes.CreateIncome;

public class CreateIncomeCommandHandler(
    IValidator<CreateIncomeCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<CreateIncomeCommand, Guid>
{
    public async Task<Guid> Handle(CreateIncomeCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var idempotencyKey = string.IsNullOrWhiteSpace(command.IdempotencyKey) ? null : command.IdempotencyKey;

        if (idempotencyKey != null
            && await FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken) is { } existing)
            return ResolveReplay(existing, command);

        var occurrence = command.ForecastOccurrenceId.HasValue
            ? await dbContext.ForecastOccurrences.FirstOrDefaultAsync(
                x => x.Id == command.ForecastOccurrenceId.Value && x.IsIncome, cancellationToken)
            : null;

        if (command.ForecastOccurrenceId.HasValue)
        {
            if (occurrence == null)
                throw new EntityNotFoundException(LocalizedMessage.Of("ForecastOccurrenceNotFound", command.ForecastOccurrenceId.Value));
            if (occurrence.ForecastOccurrenceStatusId != ForecastOccurrenceStatus.PendingId)
                throw new BadRequestException(LocalizedMessage.Of("ForecastOccurrenceNotPending", command.ForecastOccurrenceId.Value));
        }

        var normalizedDescription = command.Description.Trim();

        var income = new Income
        {
            Id = Guid.CreateVersion7(),
            Description = normalizedDescription,
            DescriptionNormalized = normalizedDescription.ToUpperInvariant(),
            ForecastOccurrenceId = command.ForecastOccurrenceId,
            Amount = command.Amount,
            Date = command.Date,
            IdempotencyKey = idempotencyKey,
        };

        if (occurrence != null)
        {
            occurrence.ForecastOccurrenceStatusId = ForecastOccurrenceStatus.ConfirmedId;
            occurrence.ValidatedAt = DateTime.UtcNow;
        }

        dbContext.Incomes.Add(income);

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

            return ResolveReplay(winner, command);
        }

        return income.Id;
    }

    private Task<Income?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        dbContext.Incomes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    private static Guid ResolveReplay(Income existing, CreateIncomeCommand command)
    {
        if (existing.IsDeleted)
            throw new ConflictException(
                LocalizedMessage.Of("IdempotencyKeyUsedByDeletedIncome"),
                entityName: nameof(Income),
                entityId: existing.Id.ToString());

        var samePayload = string.Equals(existing.Description.Trim(), command.Description.Trim(), StringComparison.Ordinal)
            && existing.Amount == command.Amount
            && existing.Date == command.Date
            && existing.ForecastOccurrenceId == command.ForecastOccurrenceId;

        if (!samePayload)
            throw new ConflictException(
                LocalizedMessage.Of("IdempotencyKeyPayloadMismatch"),
                entityName: nameof(Income),
                entityId: existing.Id.ToString());

        return existing.Id;
    }
}
