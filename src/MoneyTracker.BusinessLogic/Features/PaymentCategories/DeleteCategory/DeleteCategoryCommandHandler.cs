using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.PaymentCategories.DeleteCategory;

/// <summary>
/// Handler for deleting a payment category
/// </summary>
public class DeleteCategoryCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<DeleteCategoryCommand>
{
    public async Task Handle(DeleteCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await dbContext.PaymentCategories
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (category == null)
            throw new EntityNotFoundException($"Payment category with id {request.Id} not found");

        // Soft-deleted payments still reference the category at database level (FK with Restrict),
        // so the query filter must be bypassed.
        var hasPayments = await dbContext.Payments
            .IgnoreQueryFilters()
            .AnyAsync(p => p.PaymentCategoryId == request.Id, cancellationToken);
        if (hasPayments)
            throw new ConflictException("Cannot delete a category that has associated payments (including deleted ones).");

        var hasForecastExpenses = await dbContext.ForecastExpenses
            .AnyAsync(f => f.PaymentCategoryId == request.Id, cancellationToken);
        var hasForecastOccurrences = await dbContext.ForecastOccurrences
            .AnyAsync(o => o.PaymentCategoryId == request.Id, cancellationToken);
        if (hasForecastExpenses || hasForecastOccurrences)
            throw new ConflictException("Cannot delete a category that is used by forecast expenses or their occurrences.");

        dbContext.PaymentCategories.Remove(category);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
