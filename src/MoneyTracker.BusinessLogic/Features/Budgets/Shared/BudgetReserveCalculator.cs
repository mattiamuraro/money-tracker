namespace MoneyTracker.BusinessLogic.Features.Budgets.Shared;

/// <summary>A budget and the categories that erode it.</summary>
public sealed record BudgetDefinition(Guid Id, string Name, decimal MonthlyAmount, IReadOnlyCollection<Guid> CategoryIds);

/// <summary>Amount spent in a category on a date.</summary>
public sealed record CategoryAmount(Guid CategoryId, DateOnly Date, decimal Amount);

/// <summary>What a budget contributes to a projection.</summary>
public sealed record BudgetReserve(Guid BudgetId, string Name, decimal Budgeted, decimal Consumed, decimal Reserve);

/// <summary>
/// Turns monthly budgets into the expense still expected in a projection.
/// A budget comes on top of what is forecast: forecast expenses, and payments recorded from them, are
/// already counted by the projection and do not erode it. For every month from the one of the day after
/// the reference date to the end date, the budget is eroded only by the other payments recorded in its
/// categories (the whole month, also before the reference date); what is left, never less than zero, is
/// added. Budgets always run to the end of the month: a month cut by the end date still counts its whole
/// budget, eroded by the payments recorded up to the end date.
/// </summary>
public static class BudgetReserveCalculator
{
    public static List<BudgetReserve> Calculate(
        IEnumerable<BudgetDefinition> budgets,
        DateOnly referenceDate,
        DateOnly endDate,
        IReadOnlyCollection<CategoryAmount> recorded)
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
            decimal budgeted = 0, consumed = 0, reserve = 0;

            for (var monthStart = firstMonth; monthStart <= endDate; monthStart = monthStart.AddMonths(1))
            {
                var monthEnd = monthStart.AddMonths(1).AddDays(-1);
                var periodEnd = monthEnd < endDate ? monthEnd : endDate;
                var share = budget.MonthlyAmount;

                var monthConsumed = budgetRecorded.Where(x => x.Date >= monthStart && x.Date <= periodEnd).Sum(x => x.Amount);

                budgeted += share;
                consumed += monthConsumed;
                reserve += Math.Max(0, share - monthConsumed);
            }

            result.Add(new BudgetReserve(budget.Id, budget.Name, budgeted, consumed, reserve));
        }

        return result;
    }
}
