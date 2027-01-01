using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Budgets.Shared;

internal static class BudgetCategoryAssignment
{
    /// <summary>
    /// Every category must exist and must not already erode another active budget,
    /// otherwise the same spending would be counted against two budgets.
    /// </summary>
    internal static async Task<List<Guid>> EnsureAvailableAsync(
        MoneyTrackerDbContext dbContext, IEnumerable<Guid> categoryIds, Guid? budgetId, CancellationToken cancellationToken)
    {
        var ids = categoryIds.Distinct().ToList();

        var existing = await dbContext.PaymentCategories
            .Where(c => ids.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
        if (existing.Count != ids.Count)
            throw new BadRequestException(LocalizedMessage.Of("BudgetCategoryNotFound"));

        var taken = await dbContext.BudgetCategories
            .Where(bc => ids.Contains(bc.PaymentCategoryId) && bc.BudgetId != budgetId)
            .Select(bc => new { Category = bc.PaymentCategory.Name, Budget = bc.Budget.Name })
            .ToListAsync(cancellationToken);
        if (taken.Count > 0)
        {
            var details = string.Join(", ", taken.OrderBy(t => t.Category).Select(t => $"{t.Category} ({t.Budget})"));
            throw new ConflictException(LocalizedMessage.Of("BudgetCategoryInUse", details));
        }

        return ids;
    }

    internal static void Apply(this Budget budget, BudgetInput input, IReadOnlyCollection<Guid> categoryIds)
    {
        budget.Name = input.Name.Trim();
        budget.MonthlyAmount = input.MonthlyAmount;

        foreach (var link in budget.Categories.Where(c => !categoryIds.Contains(c.PaymentCategoryId)).ToList())
            budget.Categories.Remove(link);

        foreach (var id in categoryIds.Where(id => budget.Categories.All(c => c.PaymentCategoryId != id)))
            budget.Categories.Add(new BudgetCategory { BudgetId = budget.Id, PaymentCategoryId = id });
    }
}
