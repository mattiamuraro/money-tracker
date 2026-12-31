using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Budgets.RestoreBudget;

/// <summary>
/// Undoes a soft delete. Categories assigned to another budget in the meantime stay there and are
/// dropped from the restored one. Restoring a budget that is not deleted is a no-op.
/// </summary>
public class RestoreBudgetCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<RestoreBudgetCommand>
{
    public async Task Handle(RestoreBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets
            .IgnoreQueryFilters()
            .Include(b => b.Categories)
            .FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("BudgetNotFound", request.BudgetId));

        if (!budget.IsDeleted)
            return;

        var categoryIds = budget.Categories.Select(c => c.PaymentCategoryId).ToList();
        var taken = await dbContext.BudgetCategories
            .Where(bc => categoryIds.Contains(bc.PaymentCategoryId) && bc.BudgetId != budget.Id)
            .Select(bc => bc.PaymentCategoryId)
            .ToListAsync(cancellationToken);

        foreach (var link in budget.Categories.Where(c => taken.Contains(c.PaymentCategoryId)).ToList())
            budget.Categories.Remove(link);

        budget.IsDeleted = false;
        budget.DeletedAt = null;
        budget.DeletedBy = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
