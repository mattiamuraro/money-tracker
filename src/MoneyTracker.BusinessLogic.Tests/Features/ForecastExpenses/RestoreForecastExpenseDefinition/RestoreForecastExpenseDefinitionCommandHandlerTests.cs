using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.ForecastExpenses.RestoreForecastExpenseDefinition;
using MoneyTracker.BusinessLogic.Features.Forecasts.SynchronizeForecastOccurrences;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.ForecastExpenses.RestoreForecastExpenseDefinition;

public class RestoreForecastExpenseDefinitionCommandHandlerTests
{
    private sealed class SynchronizeSpy : IHandler<SynchronizeForecastOccurrencesCommand>
    {
        public int Calls { get; private set; }

        public Task Handle(SynchronizeForecastOccurrencesCommand request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options, null);

    private static async Task<(MoneyTrackerDbContext Db, Guid DefinitionId)> SeedAsync(bool isActive, params Guid[] occurrenceStatuses)
    {
        var db = CreateDbContext();
        var definition = new ForecastExpense
        {
            Id = Guid.NewGuid(),
            Description = "Gym",
            Amount = 45m,
            RecurrenceStart = new DateOnly(2026, 1, 1),
            IsActive = isActive,
            PaymentCategoryId = Guid.NewGuid(),
            ForecastRecurrenceRuleTypeId = Guid.NewGuid()
        };
        db.ForecastExpenses.Add(definition);
        var day = 1;
        foreach (var status in occurrenceStatuses)
        {
            db.ForecastOccurrences.Add(new ForecastOccurrence
            {
                Id = Guid.NewGuid(),
                Description = "Gym",
                Amount = 45m,
                ExpectedDate = new DateOnly(2026, 12, day++),
                ForecastOccurrenceStatusId = status,
                IsIncome = false,
                ForecastDefinitionId = definition.Id
            });
        }
        await db.SaveChangesAsync();
        return (db, definition.Id);
    }

    [Fact]
    public async Task Handle_Should_ReactivateDefinition_RevertCancelledOccurrences_AndSynchronize()
    {
        var (db, id) = await SeedAsync(false, ForecastOccurrenceStatus.CancelledId, ForecastOccurrenceStatus.ConfirmedId);
        using var _ = db;
        var sync = new SynchronizeSpy();

        await new RestoreForecastExpenseDefinitionCommandHandler(db, sync)
            .Handle(new RestoreForecastExpenseDefinitionCommand(id), CancellationToken.None);

        Assert.True((await db.ForecastExpenses.AsNoTracking().SingleAsync(x => x.Id == id, cancellationToken: TestContext.Current.CancellationToken)).IsActive);
        var statuses = await db.ForecastOccurrences.AsNoTracking()
            .OrderBy(x => x.ExpectedDate).Select(x => x.ForecastOccurrenceStatusId).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([ForecastOccurrenceStatus.PendingId, ForecastOccurrenceStatus.ConfirmedId], statuses);
        Assert.Equal(1, sync.Calls);
    }

    [Fact]
    public async Task Handle_Should_BeNoOp_When_DefinitionIsActive()
    {
        var (db, id) = await SeedAsync(true, ForecastOccurrenceStatus.CancelledId);
        using var _ = db;
        var sync = new SynchronizeSpy();

        await new RestoreForecastExpenseDefinitionCommandHandler(db, sync)
            .Handle(new RestoreForecastExpenseDefinitionCommand(id), CancellationToken.None);

        Assert.Equal(ForecastOccurrenceStatus.CancelledId,
            (await db.ForecastOccurrences.AsNoTracking().SingleAsync(cancellationToken: TestContext.Current.CancellationToken)).ForecastOccurrenceStatusId);
        Assert.Equal(0, sync.Calls);
    }

    [Fact]
    public async Task Handle_Should_Throw_When_DefinitionDoesNotExist()
    {
        using var db = CreateDbContext();

        await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            new RestoreForecastExpenseDefinitionCommandHandler(db, new SynchronizeSpy())
                .Handle(new RestoreForecastExpenseDefinitionCommand(Guid.NewGuid()), CancellationToken.None));
    }
}
