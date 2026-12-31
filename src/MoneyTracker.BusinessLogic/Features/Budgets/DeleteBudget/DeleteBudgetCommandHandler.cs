using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Budgets.DeleteBudget;

/// <summary>Soft-deletes a budget, so the deletion can be undone. Its categories become free for other budgets.</summary>
public class DeleteBudgetCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<DeleteBudgetCommand>
{
    public async Task Handle(DeleteBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets
            .FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("BudgetNotFound", request.BudgetId));

        budget.IsDeleted = true;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
