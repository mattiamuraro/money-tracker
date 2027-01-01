using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Accounts.DeleteProjectionBenchmark;
using MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;
using MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;
using MoneyTracker.BusinessLogic.Features.Accounts.SaveProjectionBenchmark;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Accounts;

public class ProjectionBenchmarkHandlerTests
{
    private static MoneyTrackerDbContext CreateDb()
    {
        var db = InMemoryDbContextFactory.Create();
        AccountTestData.SeedAccountTypes(db);
        return db;
    }

    private static FakeTimeProvider At(int year, int month, int day) =>
        new(new DateTimeOffset(year, month, day, 10, 0, 0, TimeSpan.Zero));

    private static Task<ProjectionBenchmarkDto> Save(MoneyTrackerDbContext db, TimeProvider time, bool useInvestedAmount = false) =>
        new SaveProjectionBenchmarkCommandHandler(db, new GetBalanceProjectionQueryHandler(db, time), time)
            .Handle(new SaveProjectionBenchmarkCommand(useInvestedAmount), CancellationToken.None);

    [Theory]
    [InlineData(1, 2, 2027)]
    [InlineData(6, 30, 2027)]
    [InlineData(11, 30, 2027)]
    [InlineData(12, 1, 2028)]
    [InlineData(12, 31, 2028)]
    public void TargetYear_IsTheCurrentOne_OrTheNextFromDecember(int month, int day, int expected)
    {
        Assert.Equal(expected, SaveProjectionBenchmarkCommandHandler.TargetYear(new DateOnly(2027, month, day)));
    }

    [Fact]
    public async Task Save_InDecember_FreezesTheNextYearEndProjection()
    {
        using var db = CreateDb();
        var time = At(2026, 12, 31);
        db.Accounts.AddRange(
            AccountTestData.Account(AccountType.CheckingId, 3000m, new DateOnly(2026, 12, 31)),
            AccountTestData.Account(AccountType.InvestmentId, 10000m, new DateOnly(2026, 12, 31)));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Save(db, time);

        Assert.Equal(2027, result.Year);
        Assert.Equal(new DateOnly(2027, 12, 31), result.TargetDate);
        Assert.Equal(new DateOnly(2026, 12, 31), result.SavedOn);
        Assert.Equal(new DateOnly(2026, 12, 31), result.ReferenceDate);
        Assert.Equal(3000m, result.StartingBalance);
        Assert.Equal(10000m, result.Investments);
        Assert.False(result.InvestmentsAtInvestedAmount);
        Assert.Equal(13000m, result.ProjectedBalance);
        Assert.Single(db.ProjectionBenchmarks);
    }

    [Fact]
    public async Task Save_Again_ReplacesTheTargetOfTheSameYear()
    {
        using var db = CreateDb();
        var account = AccountTestData.Account(AccountType.CheckingId, 3000m, new DateOnly(2027, 1, 2));
        var etf = AccountTestData.Account(AccountType.InvestmentId, 12000m, new DateOnly(2027, 1, 2));
        etf.InvestedAmount = 9000m;
        db.Accounts.AddRange(account, etf);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Save(db, At(2027, 1, 2));

        account.Balance = 3500m;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var result = await Save(db, At(2027, 1, 5), useInvestedAmount: true);

        Assert.Equal(2027, result.Year);
        Assert.Equal(new DateOnly(2027, 1, 5), result.SavedOn);
        Assert.True(result.InvestmentsAtInvestedAmount);
        Assert.Equal(3500m + 9000m, result.ProjectedBalance);
        Assert.Single(db.ProjectionBenchmarks);
    }

    [Fact]
    public async Task Save_WithoutBalances_IsABadRequest()
    {
        using var db = CreateDb();

        await Assert.ThrowsAsync<BadRequestException>(() => Save(db, At(2027, 1, 2)));
        Assert.Empty(db.ProjectionBenchmarks);
    }

    [Fact]
    public async Task Get_ReturnsTheTargets_MostRecentYearFirst()
    {
        using var db = CreateDb();
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 1000m, new DateOnly(2026, 1, 2)));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Save(db, At(2026, 1, 2));
        await Save(db, At(2026, 12, 31));

        var result = await new GetProjectionBenchmarksQueryHandler(db)
            .Handle(new GetProjectionBenchmarksQuery(), CancellationToken.None);

        Assert.Equal([2027, 2026], result.Select(b => b.Year));
    }

    [Fact]
    public async Task Delete_RemovesTheTarget_AndFailsWhenMissing()
    {
        using var db = CreateDb();
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 1000m, new DateOnly(2027, 1, 2)));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Save(db, At(2027, 1, 2));
        var handler = new DeleteProjectionBenchmarkCommandHandler(db);

        await handler.Handle(new DeleteProjectionBenchmarkCommand(2027), CancellationToken.None);

        Assert.Empty(db.ProjectionBenchmarks);
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => handler.Handle(new DeleteProjectionBenchmarkCommand(2027), CancellationToken.None));
    }
}
