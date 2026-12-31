using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Budgets.Shared;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Budgets.CreateBudget;

public class CreateBudgetCommandHandler(
    IValidator<CreateBudgetCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<CreateBudgetCommand, Guid>
{
    public async Task<Guid> Handle(CreateBudgetCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var categoryIds = await BudgetCategoryAssignment.EnsureAvailableAsync(dbContext, command.CategoryIds, null, cancellationToken);

        var budget = new Budget { Id = Guid.CreateVersion7(), Name = string.Empty };
        budget.Apply(command, categoryIds);

        dbContext.Budgets.Add(budget);
        await dbContext.SaveChangesAsync(cancellationToken);

        return budget.Id;
    }
}
