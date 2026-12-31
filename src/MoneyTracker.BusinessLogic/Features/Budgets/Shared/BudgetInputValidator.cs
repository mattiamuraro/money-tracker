using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Budgets.Shared;

public abstract class BudgetInputValidator<T> : AbstractValidator<T>
    where T : BudgetInput
{
    protected BudgetInputValidator()
    {
        RuleFor(x => x.Name)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage(_ => Messages.Get("BudgetNameRequired"))
            .MaximumLength(100).WithMessage(_ => Messages.Get("BudgetNameTooLong"));

        RuleFor(x => x.MonthlyAmount)
            .GreaterThan(0).WithMessage(_ => Messages.Get("BudgetAmountPositive"));

        RuleFor(x => x.CategoryIds)
            .NotEmpty().WithMessage(_ => Messages.Get("BudgetCategoriesRequired"))
            .Must(ids => ids.All(id => id != Guid.Empty)).WithMessage(_ => Messages.Get("BudgetCategoriesRequired"));
    }
}
