namespace MoneyTracker.BusinessLogic.Features.Budgets.Shared;

/// <summary>A budget and the categories that erode it.</summary>
public sealed record BudgetDefinition(Guid Id, string Name, decimal MonthlyAmount, IReadOnlyCollection<Guid> CategoryIds);

/// <summary>Amount spent (recorded) or expected (forecast) in a category on a date.</summary>
public sealed record CategoryAmount(Guid CategoryId, DateOnly Date, decimal Amount);

/// <summary>What a budget contributes to a projection.</summary>
public sealed record BudgetReserve(Guid BudgetId, string Name, decimal Budgeted, decimal Consumed, decimal Reserve);

/// <summary>
/// Turns monthly budgets into the expense still expected in a projection.
/// For every month from the one after the reference date to the end date, the budget is eroded by the
/// payments recorded in its categories (the whole month, also before the reference date) and by the
/// forecast expenses of its categories that the projection already counts; only what is left, never
/// less than zero, is added. Budgets always run to the end of the month: a month cut by the end date
/// still counts its whole budget, eroded by what the projection counts up to the end date.
/// </summary>
public static class BudgetReserveCalculator
{
    public static List<BudgetReserve> Calculate(
        IEnumerable<BudgetDefinition> budgets,
        DateOnly referenceDate,
        DateOnly endDate,
        IReadOnlyCollection<CategoryAmount> recorded,
        IReadOnlyCollection<CategoryAmount> forecast)
    {
        var result = new List<BudgetReserve>();
        if (endDate <= referenceDate)
            return result;

        var firstDay = referenceDate.AddDays(1);
        var firstMonth = new DateOnly(firstDay.Year, firstDay.Month, 1);

        foreach (var budget in budgets)
        {
            var categories = budget.CategoryIds.ToHashSet();
            var budgetRecorded = recorded.Where(x => categories.Contains(x.CategoryId)).ToList();
            var budgetForecast = forecast.Where(x => categories.Contains(x.CategoryId) && x.Date > referenceDate).ToList();
            decimal budgeted = 0, consumed = 0, reserve = 0;

            for (var monthStart = firstMonth; monthStart <= endDate; monthStart = monthStart.AddMonths(1))
            {
                var monthEnd = monthStart.AddMonths(1).AddDays(-1);
                var periodEnd = monthEnd < endDate ? monthEnd : endDate;
                var share = budget.MonthlyAmount;

                var monthConsumed =
                    budgetRecorded.Where(x => x.Date >= monthStart && x.Date <= periodEnd).Sum(x => x.Amount)
                    + budgetForecast.Where(x => x.Date >= monthStart && x.Date <= periodEnd).Sum(x => x.Amount);

                budgeted += share;
                consumed += monthConsumed;
                reserve += Math.Max(0, share - monthConsumed);
            }

            result.Add(new BudgetReserve(budget.Id, budget.Name, budgeted, consumed, reserve));
        }

        return result;
    }
}
