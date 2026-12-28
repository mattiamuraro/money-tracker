using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MoneyTracker.BusinessLogic.Features.Dashboard.GetDashboardSummary;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Dashboard.GetDashboardSummary;

/// <summary>
/// Runs the handler on a relational provider whose commands complete asynchronously, like SQL Server.
/// The InMemory provider executes synchronously and cannot reveal concurrent use of the same DbContext
/// (regression: queries were started together with Task.WhenAll and EF threw InvalidOperationException).
/// </summary>
public sealed class GetDashboardSummaryQueryHandlerRelationalTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly MoneyTrackerDbContext _db;

    public GetDashboardSummaryQueryHandlerRelationalTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _db = new MoneyTrackerDbContext(
            new DbContextOptionsBuilder<MoneyTrackerDbContext>()
                .UseSqlite(_connection)
                .AddInterceptors(new AsyncCompletionCommandInterceptor())
                .Options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Handle_ShouldNotUseTheDbContextConcurrently()
    {
        // Arrange
        _db.Users.Add(new User { Id = SystemUsers.SystemUserId, Username = SystemUsers.SystemUsername });
        _db.ForecastOccurrenceStatuses.Add(new ForecastOccurrenceStatus
        {
            Id = ForecastOccurrenceStatus.PendingId,
            Name = "Pending",
            Code = ForecastOccurrenceStatus.Pending
        });
        var categoryId = Guid.NewGuid();
        _db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Food", Code = "FOOD" });
        _db.Payments.AddRange(
            new Payment { Id = Guid.NewGuid(), Description = "Groceries", PaymentCategoryId = categoryId, Amount = 40m, Date = new DateTime(2026, 5, 3) },
            new Payment { Id = Guid.NewGuid(), Description = "Dinner", PaymentCategoryId = categoryId, Amount = 60m, Date = new DateTime(2026, 5, 20) },
            new Payment { Id = Guid.NewGuid(), Description = "Other month", PaymentCategoryId = categoryId, Amount = 999m, Date = new DateTime(2026, 6, 1) });
        _db.ForecastOccurrences.AddRange(
            new ForecastOccurrence { Id = Guid.NewGuid(), ForecastDefinitionId = Guid.NewGuid(), IsIncome = true, Description = "Salary", Amount = 2000m, ExpectedDate = new DateOnly(2026, 5, 27) },
            new ForecastOccurrence { Id = Guid.NewGuid(), ForecastDefinitionId = Guid.NewGuid(), IsIncome = false, Description = "Rent", Amount = 800m, ExpectedDate = new DateOnly(2026, 5, 5), PaymentCategoryId = categoryId });
        await _db.SaveChangesAsync(TestContext.Current.CancellationToken);
        _db.ChangeTracker.Clear();

        var handler = new GetDashboardSummaryQueryHandler(_db);

        // Act
        var result = await handler.Handle(new GetDashboardSummaryQuery { Year = 2026, Month = 5 }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, result.PaymentsCount);
        Assert.Equal(100m, result.PaymentTotal);
        Assert.Equal("Dinner", result.LatestPaymentDescription);
        Assert.Equal(2000m, result.ForecastIncomeTotal);
        Assert.Equal(800m, result.ForecastExpenseTotal);
        Assert.Equal(1200m, result.ForecastBalance);
        Assert.Equal("Rent", result.NextUpcomingExpenseDescription);
    }

    /// <summary>
    /// Makes every async command yield before executing, as a network round-trip would.
    /// </summary>
    private sealed class AsyncCompletionCommandInterceptor : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            await Task.Delay(10, cancellationToken);
            return result;
        }

        public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        {
            await Task.Delay(10, cancellationToken);
            return result;
        }
    }
}
