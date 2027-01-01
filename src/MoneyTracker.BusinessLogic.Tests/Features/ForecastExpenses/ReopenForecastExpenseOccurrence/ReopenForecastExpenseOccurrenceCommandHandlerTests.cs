using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.ForecastExpenses.ReopenForecastExpenseOccurrence;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.ForecastExpenses.ReopenForecastExpenseOccurrence;

public class ReopenForecastExpenseOccurrenceCommandHandlerTests
{
    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options, null);

    private static async Task<(MoneyTrackerDbContext Db, Guid OccurrenceId)> SeedAsync(
        Guid statusId, bool definitionActive = true, bool isIncome = false)
    {
        var db = CreateDbContext();
        var definition = new ForecastExpense
        {
            Id = Guid.NewGuid(),
            Description = "Gym",
            Amount = 45m,
            RecurrenceStart = new DateOnly(2026, 1, 1),
            IsActive = definitionActive,
        PaymentCategoryId = Guid.NewGuid(),
            ForecastRecurrenceRuleTypeId = Guid.NewGuid()
        };
        var occurrence = new ForecastOccurrence
        {
            Id = Guid.NewGuid(),
            Description = "Gym",
            Amount = 45m,
            ExpectedDate = new DateOnly(2026, 12, 27),
            ForecastOccurrenceStatusId = statusId,
            IsIncome = isIncome,
            ForecastDefinitionId = definition.Id
        };
        db.ForecastExpenses.Add(definition);
        db.ForecastOccurrences.Add(occurrence);
        await db.SaveChangesAsync();
        return (db, occurrence.Id);
    }

    private static Task<ForecastOccurrence> Reload(MoneyTrackerDbContext db, Guid id) =>
        db.ForecastOccurrences.AsNoTracking().SingleAsync(x => x.Id == id);

    [Fact]
    public async Task Handle_Should_MoveSkippedOccurrenceBackToPending()
    {
        var (db, id) = await SeedAsync(ForecastOccurrenceStatus.SkippedId);
        using var _ = db;

        await new ReopenForecastExpenseOccurrenceCommandHandler(db).Handle(new ReopenForecastExpenseOccurrenceCommand(id), CancellationToken.None);

        Assert.Equal(ForecastOccurrenceStatus.PendingId, (await Reload(db, id)).ForecastOccurrenceStatusId);
    }

    [Fact]
    public async Task Handle_Should_BeNoOp_When_AlreadyPending()
    {
        var (db, id) = await SeedAsync(ForecastOccurrenceStatus.PendingId);
        using var _ = db;

        await new ReopenForecastExpenseOccurrenceCommandHandler(db).Handle(new ReopenForecastExpenseOccurrenceCommand(id), CancellationToken.None);

        Assert.Equal(ForecastOccurrenceStatus.PendingId, (await Reload(db, id)).ForecastOccurrenceStatusId);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000102")] // confirmed
    [InlineData("00000000-0000-0000-0000-000000000104")] // cancelled
    public async Task Handle_Should_Conflict_When_OccurrenceIsNotSkipped(string statusId)
    {
        var (db, id) = await SeedAsync(Guid.Parse(statusId));
        using var _ = db;

        await Assert.ThrowsAsync<ConflictException>(() =>
            new ReopenForecastExpenseOccurrenceCommandHandler(db).Handle(new ReopenForecastExpenseOccurrenceCommand(id), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_Should_Conflict_When_DefinitionWasDeleted()
    {
        var (db, id) = await SeedAsync(ForecastOccurrenceStatus.SkippedId, definitionActive: false);
        using var _ = db;

        await Assert.ThrowsAsync<ConflictException>(() =>
            new ReopenForecastExpenseOccurrenceCommandHandler(db).Handle(new ReopenForecastExpenseOccurrenceCommand(id), CancellationToken.None));
        Assert.Equal(ForecastOccurrenceStatus.SkippedId, (await Reload(db, id)).ForecastOccurrenceStatusId);
    }

    [Fact]
    public async Task Handle_Should_ThrowNotFound_For_OccurrenceOfTheOtherKind()
    {
        var (db, id) = await SeedAsync(ForecastOccurrenceStatus.SkippedId, isIncome: true);
        using var _ = db;

        await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            new ReopenForecastExpenseOccurrenceCommandHandler(db).Handle(new ReopenForecastExpenseOccurrenceCommand(id), CancellationToken.None));
    }
}
