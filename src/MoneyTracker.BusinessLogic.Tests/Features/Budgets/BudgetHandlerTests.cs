using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Budgets.CreateBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.DeleteBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.GetBudgets;
using MoneyTracker.BusinessLogic.Features.Budgets.RestoreBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.UpdateBudget;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Budgets;

public class BudgetHandlerTests
{
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));

    private static PaymentCategory Category(MoneyTrackerDbContext db, string name)
    {
        var category = new PaymentCategory { Id = Guid.CreateVersion7(), Name = name, Code = name[..3].ToUpperInvariant() };
        db.PaymentCategories.Add(category);
        db.SaveChanges();
        return category;
    }

    private static Task<Guid> Create(MoneyTrackerDbContext db, string name, decimal amount, params Guid[] categoryIds) =>
        new CreateBudgetCommandHandler(new CreateBudgetCommandValidator(), db).Handle(
            new CreateBudgetCommand { Name = name, MonthlyAmount = amount, CategoryIds = [.. categoryIds] }, CancellationToken.None);

    private static Task Update(MoneyTrackerDbContext db, Guid id, string name, decimal amount, params Guid[] categoryIds) =>
        new UpdateBudgetCommandHandler(new UpdateBudgetCommandValidator(), db).Handle(
            new UpdateBudgetCommand { Id = id, Name = name, MonthlyAmount = amount, CategoryIds = [.. categoryIds] }, CancellationToken.None);

    private static Task<List<BudgetDto>> List(MoneyTrackerDbContext db) =>
        new GetBudgetsQueryHandler(db, Time).Handle(new GetBudgetsQuery(), CancellationToken.None);

    private static List<Guid> LinkedCategories(MoneyTrackerDbContext db, Guid budgetId) =>
        db.BudgetCategories.IgnoreQueryFilters().Where(bc => bc.BudgetId == budgetId).Select(bc => bc.PaymentCategoryId).ToList();

    [Fact]
    public async Task Create_PersistsTrimmedBudget_WithDistinctCategories()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = Category(db, "Food");

        var id = await Create(db, "  Food  ", 500m, food.Id, food.Id);

        var budget = await db.Budgets.SingleAsync(b => b.Id == id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Food", budget.Name);
        Assert.Equal(500m, budget.MonthlyAmount);
        Assert.Equal([food.Id], LinkedCategories(db, id));
    }

    [Theory]
    [InlineData("", 100)]
    [InlineData("Food", 0)]
    public async Task Create_InvalidInput_IsRejected(string name, decimal amount)
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = Category(db, "Food");

        await Assert.ThrowsAsync<ValidationException>(() => Create(db, name, amount, food.Id));
    }

    [Fact]
    public async Task Create_WithoutCategories_IsRejected()
    {
        using var db = InMemoryDbContextFactory.Create();

        await Assert.ThrowsAsync<ValidationException>(() => Create(db, "Food", 100m));
    }

    [Fact]
    public async Task Create_WithUnknownCategory_IsRejected()
    {
        using var db = InMemoryDbContextFactory.Create();

        await Assert.ThrowsAsync<BadRequestException>(() => Create(db, "Food", 100m, Guid.CreateVersion7()));
    }

    [Fact]
    public async Task Create_WithCategoryOfAnotherBudget_IsConflict()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = Category(db, "Food");
        var home = Category(db, "Home");
        await Create(db, "Food", 500m, food.Id);

        await Assert.ThrowsAsync<ConflictException>(() => Create(db, "Other", 300m, home.Id, food.Id));
    }

    [Fact]
    public async Task Update_ReplacesCategories_AndKeepsItsOwn()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = Category(db, "Food");
        var home = Category(db, "Home");
        var misc = Category(db, "Misc");
        var id = await Create(db, "Generic", 500m, food.Id, home.Id);

        await Update(db, id, "Generic spending", 700m, home.Id, misc.Id);

        var budget = await db.Budgets.SingleAsync(b => b.Id == id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Generic spending", budget.Name);
        Assert.Equal(700m, budget.MonthlyAmount);
        Assert.Equal(new[] { home.Id, misc.Id }.Order(), LinkedCategories(db, id).Order());
    }

    [Fact]
    public async Task Update_UnknownBudget_IsNotFound()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = Category(db, "Food");

        await Assert.ThrowsAsync<EntityNotFoundException>(() => Update(db, Guid.CreateVersion7(), "Food", 100m, food.Id));
    }

    [Fact]
    public async Task Delete_FreesTheCategories_AndRestoreDropsTheOnesTakenMeanwhile()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = Category(db, "Food");
        var home = Category(db, "Home");
        var id = await Create(db, "Generic", 500m, food.Id, home.Id);

        await new DeleteBudgetCommandHandler(db).Handle(new DeleteBudgetCommand(id), CancellationToken.None);
        Assert.Empty(await List(db));

        var foodBudget = await Create(db, "Food", 400m, food.Id);
        await new RestoreBudgetCommandHandler(db).Handle(new RestoreBudgetCommand(id), CancellationToken.None);

        var budgets = await List(db);
        Assert.Equal(2, budgets.Count);
        Assert.Equal([home.Id], LinkedCategories(db, id));
        Assert.Equal([food.Id], LinkedCategories(db, foodBudget));
    }

    [Fact]
    public async Task Get_ReturnsCurrentMonthConsumption_OutsideTheForecasts()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = Category(db, "Food");
        var restaurants = Category(db, "Restaurants");
        var home = Category(db, "Home");
        await Create(db, "Food", 500m, food.Id, restaurants.Id);
        db.Payments.AddRange(
            new Payment { Id = Guid.CreateVersion7(), Description = "Shop", Amount = 120m, PaymentCategoryId = food.Id, Date = new DateTime(2026, 12, 2) },
            new Payment { Id = Guid.CreateVersion7(), Description = "Dinner", Amount = 80m, PaymentCategoryId = restaurants.Id, Date = new DateTime(2026, 12, 14, 21, 0, 0) },
            new Payment { Id = Guid.CreateVersion7(), Description = "Last month", Amount = 999m, PaymentCategoryId = food.Id, Date = new DateTime(2026, 11, 30) },
            new Payment { Id = Guid.CreateVersion7(), Description = "Home", Amount = 999m, PaymentCategoryId = home.Id, Date = new DateTime(2026, 12, 5) },
            new Payment { Id = Guid.CreateVersion7(), Description = "Recorded forecast", Amount = 999m, PaymentCategoryId = food.Id, Date = new DateTime(2026, 12, 6), ForecastOccurrenceId = Guid.CreateVersion7() });
        db.ForecastOccurrences.AddRange(
            new ForecastOccurrence { Id = Guid.CreateVersion7(), Description = "Weekly shop", Amount = 150m, PaymentCategoryId = food.Id, ExpectedDate = new DateOnly(2026, 12, 20) },
            new ForecastOccurrence { Id = Guid.CreateVersion7(), Description = "Past", Amount = 999m, PaymentCategoryId = food.Id, ExpectedDate = new DateOnly(2026, 12, 13) },
            new ForecastOccurrence { Id = Guid.CreateVersion7(), Description = "January", Amount = 999m, PaymentCategoryId = food.Id, ExpectedDate = new DateOnly(2027, 1, 3) });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var budget = Assert.Single(await List(db));

        Assert.Equal(new DateOnly(2026, 12, 1), budget.Month);
        Assert.Equal(["Food", "Restaurants"], budget.Categories.Select(c => c.Name));
        // Forecasts, pending or recorded, come on top of the budget.
        Assert.Equal(200m, budget.Spent);
        Assert.Equal(300m, budget.Remaining);
    }
}
