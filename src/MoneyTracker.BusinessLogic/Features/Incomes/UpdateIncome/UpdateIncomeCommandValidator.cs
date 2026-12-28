using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Incomes.UpdateIncome;

public class UpdateIncomeCommandValidator : AbstractValidator<UpdateIncomeCommand>
{
    public UpdateIncomeCommandValidator()
    {
        RuleFor(x => x.IncomeId)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("IncomeIdRequired"));

        RuleFor(x => x.Description)
            .MaximumLength(100)
            .WithMessage(_ => Messages.Get("DescriptionTooLong"))
            .When(x => !string.IsNullOrWhiteSpace(x.Description));

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage(_ => Messages.Get("AmountMustBePositive"))
            .PrecisionScale(18, 2, true)
            .WithMessage(_ => Messages.Get("AmountMaxTwoDecimals"))
            .When(x => x.Amount.HasValue);
    }
}
