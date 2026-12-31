using MoneyTracker.BusinessLogic.Features.Budgets.Shared;

namespace MoneyTracker.BusinessLogic.Tests.Features.Budgets;

public class BudgetReserveCalculatorTests
{
    private static readonly Guid Food = Guid.CreateVersion7();
    private static readonly Guid Restaurants = Guid.CreateVersion7();
    private static readonly Guid Other = Guid.CreateVersion7();
    private static readonly DateOnly Reference = new(2026, 12, 15);

    private static BudgetDefinition FoodBudget(decimal amount = 500m) =>
        new(Guid.CreateVersion7(), "Food", amount, [Food, Restaurants]);

    private static CategoryAmount At(Guid category, int year, int month, int day, decimal amount) =>
        new(category, new DateOnly(year, month, day), amount);

    [Fact]
    public void Calculate_ErodesTheWholeMonth_IncludingPaymentsBeforeTheReferenceDate()
    {
        var recorded = new[]
        {
            At(Food, 2026, 12, 3, 200m),
            At(Restaurants, 2026, 12, 20, 50m),
            At(Other, 2026, 12, 21, 999m),
            At(Food, 2026, 11, 30, 999m)
        };

        var reserve = Assert.Single(BudgetReserveCalculator.Calculate([FoodBudget()], Reference, new DateOnly(2026, 12, 31), recorded, []));

        Assert.Equal(500m, reserve.Budgeted);
        Assert.Equal(250m, reserve.Consumed);
        Assert.Equal(250m, reserve.Reserve);
    }

    [Fact]
    public void Calculate_CountsForecastExpensesAfterTheReferenceDate_AndNeverGoesBelowZero()
    {
        var forecast = new[]
        {
            At(Food, 2026, 12, 10, 999m),
            At(Food, 2026, 12, 20, 300m),
            At(Food, 2026, 12, 27, 300m)
        };

        var reserve = Assert.Single(BudgetReserveCalculator.Calculate([FoodBudget()], Reference, new DateOnly(2026, 12, 31), [], forecast));

        Assert.Equal(600m, reserve.Consumed);
        Assert.Equal(0m, reserve.Reserve);
    }

    [Fact]
    public void Calculate_AddsEveryMonth_AndAnOverrunDoesNotEatOtherMonths()
    {
        var recorded = new[] { At(Food, 2026, 12, 5, 800m) };
        var forecast = new[] { At(Food, 2027, 1, 10, 100m) };

        var reserve = Assert.Single(BudgetReserveCalculator.Calculate([FoodBudget()], Reference, new DateOnly(2027, 2, 28), recorded, forecast));

        Assert.Equal(1500m, reserve.Budgeted);
        Assert.Equal(900m, reserve.Consumed);
        Assert.Equal(0m + 400m + 500m, reserve.Reserve);
    }

    [Fact]
    public void Calculate_CountsTheWholeBudgetOfAMonthCutByTheEndDate()
    {
        var recorded = new[] { At(Food, 2027, 1, 5, 60m) };
        var forecast = new[] { At(Food, 2027, 1, 8, 40m), At(Food, 2027, 1, 20, 999m) };

        var reserve = Assert.Single(BudgetReserveCalculator.Calculate([FoodBudget(310m)], new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 10), recorded, forecast));

        Assert.Equal(310m, reserve.Budgeted);
        Assert.Equal(100m, reserve.Consumed);
        Assert.Equal(210m, reserve.Reserve);
    }

    [Fact]
    public void Calculate_StartsFromTheMonthAfterAReferenceDateAtMonthEnd()
    {
        var recorded = new[] { At(Food, 2026, 12, 5, 100m) };

        var reserve = Assert.Single(BudgetReserveCalculator.Calculate([FoodBudget()], new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 31), recorded, []));

        Assert.Equal(500m, reserve.Budgeted);
        Assert.Equal(500m, reserve.Reserve);
    }

    [Fact]
    public void Calculate_ReturnsNothing_WhenTheEndDateIsNotAfterTheReferenceDate()
    {
        Assert.Empty(BudgetReserveCalculator.Calculate([FoodBudget()], Reference, Reference, [], []));
    }
}
