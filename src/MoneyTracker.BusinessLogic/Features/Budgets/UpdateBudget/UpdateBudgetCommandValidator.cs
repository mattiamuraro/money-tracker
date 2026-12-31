using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Budgets.Shared;

namespace MoneyTracker.BusinessLogic.Features.Budgets.UpdateBudget;

public class UpdateBudgetCommandValidator : BudgetInputValidator<UpdateBudgetCommand>
{
    public UpdateBudgetCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage(_ => Messages.Get("BudgetIdRequired"));
    }
}
