using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Features.Forecasts.SynchronizeForecastOccurrences;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Forecasts.SynchronizeForecastOccurrences;

/// <summary>
/// Regression tests: past pending occurrences, legacy duplicates and deterministic "today".
/// Today is fixed at 2026-06-15, so the window is 2026-06-01 .. 2026-08-31.
/// </summary>
public class SynchronizeForecastOccurrencesRobustnessTests
{
    private static readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options, null);

    private static async Task<(Guid RuleId, Guid CategoryId)> SeedReferenceDataAsync(MoneyTrackerDbContext db)
    {
        var ruleId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        db.ForecastRecurrenceRuleTypes.Add(new ForecastRecurrenceRuleType { Id = ruleId, Name = "Month", Code = ForecastRecurrenceRuleType.Month });
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Housing", Code = "HSG" });
        await db.SaveChangesAsync();
        return (ruleId, categoryId);
    }

    private static ForecastExpense Rent(Guid ruleId, Guid categoryId, decimal amount, bool isActive = true) => new()
    {
        Id = Guid.NewGuid(),
        Description = "Rent",
        Amount = amount,
        RecurrenceStart = new DateOnly(2026, 1, 5),
        Interval = 1,
        ForecastRecurrenceRuleTypeId = ruleId,
        PaymentCategoryId = categoryId,
        IsActive = isActive
    };

    private static ForecastOccurrence Occurrence(Guid definitionId, DateOnly date, decimal amount, Guid statusId, Guid? categoryId = null) => new()
    {
        Id = Guid.NewGuid(),
        ForecastDefinitionId = definitionId,
        IsIncome = false,
        Description = "Rent",
        Amount = amount,
        ExpectedDate = date,
        PaymentCategoryId = categoryId,
        ForecastOccurrenceStatusId = statusId
    };

    [Fact]
    public async Task Handle_ShouldRealignPastPendingOccurrences_WhenDefinitionChanged()
    {
        using var db = CreateDbContext();
        var (ruleId, categoryId) = await SeedReferenceDataAsync(db);
        var rent = Rent(ruleId, categoryId, amount: 900m);
        db.ForecastExpenses.Add(rent);
        var pastPending = Occurrence(rent.Id, new DateOnly(2026, 5, 5), 800m, ForecastOccurrenceStatus.PendingId, categoryId);
        db.ForecastOccurrences.Add(pastPending);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await new SynchronizeForecastOccurrencesCommandHandler(db, Clock).Handle(new SynchronizeForecastOccurrencesCommand(), CancellationToken.None);

        var reloaded = await db.ForecastOccurrences.AsNoTracking().SingleAsync(x => x.Id == pastPending.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(900m, reloaded.Amount);
        Assert.Equal(ForecastOccurrenceStatus.PendingId, reloaded.ForecastOccurrenceStatusId);
    }

    [Fact]
    public async Task Handle_ShouldCancelPastPendingOccurrences_WhenDefinitionIsNoLongerActive()
    {
        using var db = CreateDbContext();
        var (ruleId, categoryId) = await SeedReferenceDataAsync(db);
        var rent = Rent(ruleId, categoryId, amount: 900m, isActive: false);
        db.ForecastExpenses.Add(rent);
        var pastPending = Occurrence(rent.Id, new DateOnly(2026, 5, 5), 900m, ForecastOccurrenceStatus.PendingId, categoryId);
        db.ForecastOccurrences.Add(pastPending);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await new SynchronizeForecastOccurrencesCommandHandler(db, Clock).Handle(new SynchronizeForecastOccurrencesCommand(), CancellationToken.None);

        var reloaded = await db.ForecastOccurrences.AsNoTracking().SingleAsync(x => x.Id == pastPending.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ForecastOccurrenceStatus.CancelledId, reloaded.ForecastOccurrenceStatusId);
    }

    [Fact]
    public async Task Handle_ShouldNotCreateOccurrencesBeforeTheWindow()
    {
        using var db = CreateDbContext();
        var (ruleId, categoryId) = await SeedReferenceDataAsync(db);
        var rent = Rent(ruleId, categoryId, amount: 900m);
        db.ForecastExpenses.Add(rent);
        // A pending occurrence from March extends the generation range backwards...
        db.ForecastOccurrences.Add(Occurrence(rent.Id, new DateOnly(2026, 3, 5), 900m, ForecastOccurrenceStatus.PendingId, categoryId));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await new SynchronizeForecastOccurrencesCommandHandler(db, Clock).Handle(new SynchronizeForecastOccurrencesCommand(), CancellationToken.None);

        // ...but April and May must not be created retroactively.
        var dates = await db.ForecastOccurrences.AsNoTracking().Select(x => x.ExpectedDate).OrderBy(x => x).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(
            [new DateOnly(2026, 3, 5), new DateOnly(2026, 6, 5), new DateOnly(2026, 7, 5), new DateOnly(2026, 8, 5)],
            dates);
    }

    [Fact]
    public async Task Handle_ShouldTolerateLegacyDuplicateOccurrences_AndNotAddMore()
    {
        using var db = CreateDbContext();
        var (ruleId, categoryId) = await SeedReferenceDataAsync(db);
        var rent = Rent(ruleId, categoryId, amount: 900m);
        db.ForecastExpenses.Add(rent);
        var june = new DateOnly(2026, 6, 5);
        db.ForecastOccurrences.AddRange(
            Occurrence(rent.Id, june, 900m, ForecastOccurrenceStatus.PendingId, categoryId),
            Occurrence(rent.Id, june, 900m, ForecastOccurrenceStatus.PendingId, categoryId));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var exception = await Record.ExceptionAsync(() =>
            new SynchronizeForecastOccurrencesCommandHandler(db, Clock).Handle(new SynchronizeForecastOccurrencesCommand(), CancellationToken.None));

        Assert.Null(exception);
        Assert.Equal(2, await db.ForecastOccurrences.CountAsync(x => x.ExpectedDate == june, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, await db.ForecastOccurrences.CountAsync(x => x.ExpectedDate == new DateOnly(2026, 7, 5), cancellationToken: TestContext.Current.CancellationToken));
    }
}
