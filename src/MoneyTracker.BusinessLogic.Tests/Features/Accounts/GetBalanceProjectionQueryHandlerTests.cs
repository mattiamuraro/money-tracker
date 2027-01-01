using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Accounts;

public class GetBalanceProjectionQueryHandlerTests
{
    private static readonly DateOnly Reference = new(2026, 12, 15);
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));

    private static MoneyTrackerDbContext CreateDb()
    {
        var db = InMemoryDbContextFactory.Create();
        AccountTestData.SeedAccountTypes(db);
        return db;
    }

    private static Task<BalanceProjectionDto> Project(MoneyTrackerDbContext db, int year = 2026, int month = 12) =>
        new GetBalanceProjectionQueryHandler(db, Time).Handle(GetBalanceProjectionQuery.ForMonth(year, month), CancellationToken.None);

    private static ForecastOccurrence Occurrence(decimal amount, DateOnly date, bool isIncome, Guid? statusId = null) => new()
    {
        Id = Guid.CreateVersion7(),
        ForecastDefinitionId = Guid.CreateVersion7(),
        Description = "Forecast",
        Amount = amount,
        ExpectedDate = date,
        IsIncome = isIncome,
        ForecastOccurrenceStatusId = statusId ?? ForecastOccurrenceStatus.PendingId
    };

    [Fact]
    public async Task Handle_WithOnlyInvestments_ReturnsNoProjection()
    {
        using var db = CreateDb();
        db.Accounts.Add(AccountTestData.Account(AccountType.InvestmentId, 500m, Reference));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Project(db);

        Assert.Equal(0, result.AccountCount);
        Assert.Null(result.ReferenceDate);
        Assert.Null(result.ProjectedBalance);
        Assert.Equal(new DateOnly(2026, 12, 31), result.EndDate);
    }

    [Fact]
    public async Task Handle_SubtractsCreditCardDebt_AndAddsInvestmentsSeparately()
    {
        using var db = CreateDb();
        db.Accounts.AddRange(
            AccountTestData.Account(AccountType.CheckingId, 2000m, Reference),
            AccountTestData.Account(AccountType.CashId, 150m, Reference),
            AccountTestData.Account(AccountType.CreditCardId, 300m, Reference),
            AccountTestData.Account(AccountType.InvestmentId, 10000m, Reference));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Project(db);

        Assert.Equal(3, result.AccountCount);
        Assert.Equal(1850m, result.StartingBalance);
        Assert.Equal(10000m, result.Investments);
        Assert.Equal(1850m + 10000m, result.ProjectedBalance);
        Assert.False(result.InvestmentsAtInvestedAmount);
    }

    [Fact]
    public async Task Handle_WithInvestedValuation_UsesTheInvestedCapital_FallingBackToTheMarketValue()
    {
        using var db = CreateDb();
        var etf = AccountTestData.Account(AccountType.InvestmentId, 12000m, Reference);
        etf.InvestedAmount = 9000m;
        db.Accounts.AddRange(
            AccountTestData.Account(AccountType.CheckingId, 1000m, Reference),
            etf,
            AccountTestData.Account(AccountType.InvestmentId, 500m, Reference));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await new GetBalanceProjectionQueryHandler(db, Time)
            .Handle(new GetBalanceProjectionQuery(new DateOnly(2026, 12, 31), useInvestedAmount: true), CancellationToken.None);

        Assert.True(result.InvestmentsAtInvestedAmount);
        Assert.Equal(9500m, result.Investments);
        Assert.Equal(1000m + 9500m, result.ProjectedBalance);
    }

    [Fact]
    public async Task Handle_AppliesOnlyMovementsAfterReferenceDate_UpToEndOfMonth()
    {
        using var db = CreateDb();
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 1000m, Reference));
        db.Incomes.AddRange(
            new Income { Id = Guid.CreateVersion7(), Description = "Before", Amount = 999m, Date = new DateTime(2026, 12, 15) },
            new Income { Id = Guid.CreateVersion7(), Description = "After", Amount = 200m, Date = new DateTime(2026, 12, 16) },
            new Income { Id = Guid.CreateVersion7(), Description = "Next month", Amount = 999m, Date = new DateTime(2027, 1, 1) });
        db.Payments.AddRange(
            new Payment { Id = Guid.CreateVersion7(), Description = "Before", Amount = 999m, Date = new DateTime(2026, 12, 10) },
            new Payment { Id = Guid.CreateVersion7(), Description = "After", Amount = 50m, Date = new DateTime(2026, 12, 31, 18, 0, 0) },
            new Payment { Id = Guid.CreateVersion7(), Description = "Deleted", Amount = 999m, Date = new DateTime(2026, 12, 20), IsDeleted = true });
        db.ForecastOccurrences.AddRange(
            Occurrence(999m, Reference, isIncome: false),
            Occurrence(400m, new DateOnly(2026, 12, 20), isIncome: false),
            Occurrence(100m, new DateOnly(2026, 12, 27), isIncome: true),
            Occurrence(999m, new DateOnly(2026, 12, 22), isIncome: false, ForecastOccurrenceStatus.ConfirmedId),
            Occurrence(999m, new DateOnly(2027, 1, 2), isIncome: false));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Project(db);

        Assert.Equal(200m, result.RecordedIncome);
        Assert.Equal(50m, result.RecordedExpenses);
        Assert.Equal(100m, result.PendingIncome);
        Assert.Equal(400m, result.PendingExpenses);
        Assert.Equal(1000m + 200m - 50m + 100m - 400m, result.ProjectedBalance);
    }

    [Fact]
    public async Task Handle_UsesMostRecentBalanceDate_AsReference()
    {
        using var db = CreateDb();
        db.Accounts.AddRange(
            AccountTestData.Account(AccountType.CheckingId, 1000m, new DateOnly(2026, 12, 1)),
            AccountTestData.Account(AccountType.CashId, 100m, Reference));
        db.Payments.Add(new Payment { Id = Guid.CreateVersion7(), Description = "Between", Amount = 70m, Date = new DateTime(2026, 12, 5) });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Project(db);

        Assert.Equal(Reference, result.ReferenceDate);
        Assert.Equal(new DateOnly(2026, 12, 1), result.OldestBalanceDate);
        Assert.Equal(0m, result.RecordedExpenses);
        Assert.Equal(1100m, result.ProjectedBalance);
    }

    [Fact]
    public async Task Handle_MonthEndingBeforeReference_ReturnsNoProjection()
    {
        using var db = CreateDb();
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 1000m, Reference));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Project(db, 2026, 11);

        Assert.True(result.EndsBeforeReference);
        Assert.Null(result.ProjectedBalance);
    }

    [Fact]
    public async Task Handle_FlagsMonthsBeyondTheForecastWindow()
    {
        using var db = CreateDb();
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 1000m, Reference));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.False((await Project(db, 2027, 2)).ExceedsForecastWindow);
        Assert.True((await Project(db, 2027, 3)).ExceedsForecastWindow);
    }

    [Fact]
    public async Task Handle_AlwaysAddsOpenReceivables_WhateverTheirExpectedDate()
    {
        using var db = CreateDb();
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 1000m, Reference));
        Receivable Receivable(decimal amount, DateOnly? expected, DateOnly? closed = null, bool deleted = false, DateOnly? start = null) => new()
        {
            Id = Guid.CreateVersion7(),
            Description = "Loan",
            Counterparty = "Marco",
            Amount = amount,
            StartDate = start ?? new DateOnly(2026, 1, 1),
            ExpectedCloseDate = expected,
            ClosedDate = closed,
            IsDeleted = deleted
        };
        db.Receivables.AddRange(
            Receivable(100m, new DateOnly(2026, 12, 20)),
            Receivable(200m, new DateOnly(2026, 11, 1)),
            Receivable(400m, new DateOnly(2027, 6, 5)),
            Receivable(800m, null),
            Receivable(999m, new DateOnly(2026, 12, 21), closed: new DateOnly(2026, 12, 10)),
            Receivable(999m, new DateOnly(2026, 12, 22), deleted: true),
            Receivable(999m, null, start: new DateOnly(2027, 1, 10)));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Project(db);

        Assert.Equal(1500m, result.OpenReceivables);
        Assert.Equal(2500m, result.ProjectedBalance);
    }

    [Fact]
    public async Task Handle_AnyHorizon_EstimatesRecurrencesBeyondTheGeneratedWindow()
    {
        using var db = CreateDb();
        var monthly = new ForecastRecurrenceRuleType { Id = Guid.CreateVersion7(), Name = "Month", Code = ForecastRecurrenceRuleType.Month };
        db.ForecastRecurrenceRuleTypes.Add(monthly);
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 1000m, Reference));
        db.ForecastIncomes.Add(new ForecastIncome
        {
            Id = Guid.CreateVersion7(),
            Description = "Salary",
            Amount = 2000m,
            RecurrenceStart = new DateOnly(2026, 1, 27),
            Interval = 1,
            ForecastRecurrenceRuleTypeId = monthly.Id
        });
        db.ForecastExpenses.Add(new ForecastExpense
        {
            Id = Guid.CreateVersion7(),
            Description = "Old rent",
            Amount = 999m,
            RecurrenceStart = new DateOnly(2026, 1, 1),
            RecurrenceEnd = new DateOnly(2027, 2, 1),
            Interval = 1,
            ForecastRecurrenceRuleTypeId = monthly.Id
        });
        // Inside the window (until 2027-02-28) only generated occurrences count; one beyond it is ignored.
        db.ForecastOccurrences.AddRange(
            Occurrence(2000m, new DateOnly(2027, 1, 27), isIncome: true),
            Occurrence(2000m, new DateOnly(2027, 2, 27), isIncome: true),
            Occurrence(5000m, new DateOnly(2027, 3, 27), isIncome: true));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await new GetBalanceProjectionQueryHandler(db, Time)
            .Handle(new GetBalanceProjectionQuery(new DateOnly(2027, 4, 30)), CancellationToken.None);

        Assert.True(result.ExceedsForecastWindow);
        Assert.Equal(new DateOnly(2027, 4, 30), result.EndDate);
        Assert.Equal(4 * 2000m, result.PendingIncome);
        Assert.Equal(0m, result.PendingExpenses);
        Assert.Equal(1000m + 8000m, result.ProjectedBalance);
    }

    [Fact]
    public async Task Handle_SubtractsWhatIsLeftOfTheBudgets()
    {
        using var db = CreateDb();
        var food = Guid.CreateVersion7();
        var home = Guid.CreateVersion7();
        var other = Guid.CreateVersion7();
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 3000m, Reference));
        db.Budgets.AddRange(
            new Budget
            {
                Id = Guid.CreateVersion7(),
                Name = "Food",
                MonthlyAmount = 500m,
                Categories = [new BudgetCategory { PaymentCategoryId = food }]
            },
            new Budget
            {
                Id = Guid.CreateVersion7(),
                Name = "Home",
                MonthlyAmount = 300m,
                Categories = [new BudgetCategory { PaymentCategoryId = home }]
            },
            new Budget
            {
                Id = Guid.CreateVersion7(),
                Name = "Deleted",
                MonthlyAmount = 999m,
                IsDeleted = true,
                Categories = [new BudgetCategory { PaymentCategoryId = other }]
            });
        db.Payments.AddRange(
            new Payment { Id = Guid.CreateVersion7(), Description = "Before", Amount = 200m, PaymentCategoryId = food, Date = new DateTime(2026, 12, 5) },
            new Payment { Id = Guid.CreateVersion7(), Description = "After", Amount = 100m, PaymentCategoryId = food, Date = new DateTime(2026, 12, 20) },
            new Payment { Id = Guid.CreateVersion7(), Description = "Recorded forecast", Amount = 50m, PaymentCategoryId = food, Date = new DateTime(2026, 12, 21), ForecastOccurrenceId = Guid.CreateVersion7() });
        var weekly = Occurrence(350m, new DateOnly(2026, 12, 22), isIncome: false);
        weekly.PaymentCategoryId = home;
        db.ForecastOccurrences.Add(weekly);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Project(db);

        // Food: 500 - (200 + 100) recorded outside the forecasts; Home: the forecast does not erode it.
        Assert.Equal(200m + 300m, result.BudgetReserve);
        Assert.Equal(["Food", "Home"], result.Budgets.Select(b => b.Name));
        Assert.Equal(200m, result.Budgets[0].Reserve);
        Assert.Equal(300m, result.Budgets[0].Consumed);
        Assert.Equal(300m, result.Budgets[1].Reserve);
        Assert.Equal(0m, result.Budgets[1].Consumed);
        Assert.Equal(3000m - 100m - 50m - 350m - 500m, result.ProjectedBalance);
    }

    [Fact]
    public async Task Handle_EstimatedRecurrencesBeyondTheWindow_DoNotErodeTheBudgets()
    {
        using var db = CreateDb();
        var food = Guid.CreateVersion7();
        var monthly = new ForecastRecurrenceRuleType { Id = Guid.CreateVersion7(), Name = "Month", Code = ForecastRecurrenceRuleType.Month };
        db.ForecastRecurrenceRuleTypes.Add(monthly);
        db.Accounts.Add(AccountTestData.Account(AccountType.CheckingId, 5000m, Reference));
        db.Budgets.Add(new Budget
        {
            Id = Guid.CreateVersion7(),
            Name = "Food",
            MonthlyAmount = 500m,
            Categories = [new BudgetCategory { PaymentCategoryId = food }]
        });
        db.ForecastExpenses.Add(new ForecastExpense
        {
            Id = Guid.CreateVersion7(),
            Description = "Groceries",
            Amount = 200m,
            PaymentCategoryId = food,
            RecurrenceStart = new DateOnly(2027, 3, 10),
            Interval = 1,
            ForecastRecurrenceRuleTypeId = monthly.Id
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await new GetBalanceProjectionQueryHandler(db, Time)
            .Handle(new GetBalanceProjectionQuery(new DateOnly(2027, 3, 31)), CancellationToken.None);

        // Dec (from the 16th, whole budget), Jan, Feb, Mar: 500 each, on top of the 200 estimated.
        Assert.Equal(200m, result.PendingExpenses);
        Assert.Equal(2000m, result.BudgetReserve);
        Assert.Equal(5000m - 200m - 2000m, result.ProjectedBalance);
    }
}
