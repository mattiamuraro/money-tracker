using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Time;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Budgets.GetBudgets;

/// <summary>Budgets ordered by name, each with what its categories spent and still plan to spend this month.</summary>
public class GetBudgetsQueryHandler(MoneyTrackerDbContext dbContext, TimeProvider timeProvider)
    : IHandler<GetBudgetsQuery, List<BudgetDto>>
{
    public async Task<List<BudgetDto>> Handle(GetBudgetsQuery request, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetLocalToday();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var budgets = await dbContext.Budgets
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BudgetDto
            {
                Id = b.Id,
                Name = b.Name,
                MonthlyAmount = b.MonthlyAmount,
                Month = monthStart,
                ModifiedAt = b.ModifiedAt,
                Categories = b.Categories
                    .OrderBy(c => c.PaymentCategory.Name)
                    .Select(c => new BudgetCategoryDto { Id = c.PaymentCategoryId, Name = c.PaymentCategory.Name })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        if (budgets.Count == 0)
            return budgets;

        var from = monthStart.ToDateTime(TimeOnly.MinValue);
        var to = monthEnd.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var spent = await dbContext.Payments
            .Where(p => p.Date >= from && p.Date < to)
            .GroupBy(p => p.PaymentCategoryId)
            .Select(g => new { CategoryId = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Amount, cancellationToken);

        var planned = await dbContext.ForecastOccurrences
            .Where(o => !o.IsIncome
                && o.PaymentCategoryId != null
                && o.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.PendingId
                && o.ExpectedDate >= today
                && o.ExpectedDate <= monthEnd)
            .GroupBy(o => o.PaymentCategoryId!.Value)
            .Select(g => new { CategoryId = g.Key, Amount = g.Sum(o => o.Amount) })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Amount, cancellationToken);

        foreach (var budget in budgets)
        {
            budget.Spent = budget.Categories.Sum(c => spent.GetValueOrDefault(c.Id));
            budget.Planned = budget.Categories.Sum(c => planned.GetValueOrDefault(c.Id));
            budget.Remaining = budget.MonthlyAmount - budget.Spent - budget.Planned;
        }

        return budgets;
    }
}
