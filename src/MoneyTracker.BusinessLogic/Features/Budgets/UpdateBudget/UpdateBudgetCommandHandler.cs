using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Budgets.Shared;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Budgets.UpdateBudget;

public class UpdateBudgetCommandHandler(
    IValidator<UpdateBudgetCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<UpdateBudgetCommand>
{
    public async Task Handle(UpdateBudgetCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var budget = await dbContext.Budgets
            .Include(b => b.Categories)
            .FirstOrDefaultAsync(b => b.Id == command.Id, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("BudgetNotFound", command.Id));

        var categoryIds = await BudgetCategoryAssignment.EnsureAvailableAsync(dbContext, command.CategoryIds, budget.Id, cancellationToken);

        budget.Apply(command, categoryIds);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
