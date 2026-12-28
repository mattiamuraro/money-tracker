using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Incomes.CreateIncome;

public class CreateIncomeCommandValidator : AbstractValidator<CreateIncomeCommand>
{
    public CreateIncomeCommandValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("DescriptionRequired"))
            .MaximumLength(100)
            .WithMessage(_ => Messages.Get("DescriptionTooLong"));

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage(_ => Messages.Get("AmountMustBePositive"))
            .PrecisionScale(18, 2, true)
            .WithMessage(_ => Messages.Get("AmountMaxTwoDecimals"));

        RuleFor(x => x.Date)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("DateRequired"));

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(256)
            .WithMessage(_ => Messages.Get("IdempotencyKeyTooLong"))
            .When(x => !string.IsNullOrWhiteSpace(x.IdempotencyKey));
    }
}
