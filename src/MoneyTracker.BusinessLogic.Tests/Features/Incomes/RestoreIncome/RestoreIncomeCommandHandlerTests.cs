using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Incomes.RestoreIncome;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Incomes.RestoreIncome;

public class RestoreIncomeCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options, null);

    private static RestoreIncomeCommandHandler CreateHandler(MoneyTrackerDbContext db) =>
        new(db, new FakeTimeProvider(Now));

    private static Income NewIncome(Guid? occurrenceId = null, bool isDeleted = true) => new()
    {
        Id = Guid.NewGuid(),
        Description = "Electricity",
        Amount = 80m,
        Date = new DateTime(2026, 12, 10),
        ForecastOccurrenceId = occurrenceId,
        IsDeleted = isDeleted,
        DeletedAt = isDeleted ? new DateTime(2026, 12, 27) : null,
        DeletedBy = isDeleted ? Guid.NewGuid() : null
    };

    private static ForecastOccurrence NewOccurrence(Guid statusId) => new()
    {
        Id = Guid.NewGuid(),
        Description = "Electricity",
        Amount = 80m,
        ExpectedDate = new DateOnly(2026, 12, 9),
        ForecastOccurrenceStatusId = statusId,
        IsIncome = true,
        ForecastDefinitionId = Guid.NewGuid()
    };

    private static Task<Income> Reload(MoneyTrackerDbContext db, Guid id) =>
        db.Incomes.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id);

    [Fact]
    public async Task Handle_Should_ThrowNotFound_When_IncomeDoesNotExist()
    {
        using var db = CreateDbContext();

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => CreateHandler(db).Handle(new RestoreIncomeCommand(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_Should_Restore_And_ClearDeletionAudit_When_IncomeIsDeleted()
    {
        using var db = CreateDbContext();
        var income = NewIncome();
        db.Incomes.Add(income);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestoreIncomeCommand(income.Id), CancellationToken.None);

        var restored = await Reload(db, income.Id);
        Assert.False(restored.IsDeleted);
        Assert.Null(restored.DeletedAt);
        Assert.Null(restored.DeletedBy);
    }

    [Fact]
    public async Task Handle_Should_DoNothing_When_IncomeIsNotDeleted()
    {
        using var db = CreateDbContext();
        var income = NewIncome(isDeleted: false);
        db.Incomes.Add(income);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestoreIncomeCommand(income.Id), CancellationToken.None);

        Assert.False((await Reload(db, income.Id)).IsDeleted);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000101")] // pending (delete with Reopen)
    [InlineData("00000000-0000-0000-0000-000000000103")] // skipped (delete with Skip)
    public async Task Handle_Should_ConfirmLinkedOccurrenceAgain(string statusId)
    {
        using var db = CreateDbContext();
        var occurrence = NewOccurrence(Guid.Parse(statusId));
        var income = NewIncome(occurrence.Id);
        db.ForecastOccurrences.Add(occurrence);
        db.Incomes.Add(income);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestoreIncomeCommand(income.Id), CancellationToken.None);

        var reloaded = await db.ForecastOccurrences.AsNoTracking().SingleAsync(x => x.Id == occurrence.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ForecastOccurrenceStatus.ConfirmedId, reloaded.ForecastOccurrenceStatusId);
        Assert.Equal(Now.UtcDateTime, reloaded.ValidatedAt);
        Assert.False((await Reload(db, income.Id)).IsDeleted);
    }

    [Fact]
    public async Task Handle_Should_Conflict_When_OccurrenceWasRecordedByAnotherIncome()
    {
        using var db = CreateDbContext();
        var occurrence = NewOccurrence(ForecastOccurrenceStatus.ConfirmedId);
        var deleted = NewIncome(occurrence.Id);
        var replacement = NewIncome(occurrence.Id, isDeleted: false);
        db.ForecastOccurrences.Add(occurrence);
        db.Incomes.AddRange(deleted, replacement);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ConflictException>(
            () => CreateHandler(db).Handle(new RestoreIncomeCommand(deleted.Id), CancellationToken.None));

        Assert.True((await Reload(db, deleted.Id)).IsDeleted);
    }

    [Fact]
    public async Task Handle_Should_IgnoreOtherDeletedIncomes_When_CheckingTheOccurrence()
    {
        using var db = CreateDbContext();
        var occurrence = NewOccurrence(ForecastOccurrenceStatus.PendingId);
        var target = NewIncome(occurrence.Id);
        var otherDeleted = NewIncome(occurrence.Id);
        db.ForecastOccurrences.Add(occurrence);
        db.Incomes.AddRange(target, otherDeleted);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestoreIncomeCommand(target.Id), CancellationToken.None);

        Assert.False((await Reload(db, target.Id)).IsDeleted);
    }

    [Fact]
    public async Task Handle_Should_Restore_When_LinkedOccurrenceNoLongerExists()
    {
        using var db = CreateDbContext();
        var income = NewIncome(Guid.NewGuid());
        db.Incomes.Add(income);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestoreIncomeCommand(income.Id), CancellationToken.None);

        Assert.False((await Reload(db, income.Id)).IsDeleted);
    }
}
