using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.CreateForecastExpenseDefinition;

public class CreateForecastExpenseDefinitionCommandValidator : AbstractValidator<CreateForecastExpenseDefinitionCommand>
{
    public CreateForecastExpenseDefinitionCommandValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(100)
            .WithMessage(_ => Messages.Get("DescriptionTooLong"));

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage(_ => Messages.Get("AmountMustBePositive"))
            .PrecisionScale(18, 2, true)
            .WithMessage(_ => Messages.Get("AmountMaxTwoDecimals"));

        RuleFor(x => x.Interval)
            .GreaterThan(0)
            .WithMessage(_ => Messages.Get("IntervalMustBePositive"));

        RuleFor(x => x.RecurrenceEnd)
            .GreaterThanOrEqualTo(x => x.RecurrenceStart)
            .WithMessage(_ => Messages.Get("RecurrenceEndBeforeStart"))
            .When(x => x.RecurrenceEnd.HasValue);

        RuleFor(x => x.PaymentCategoryId)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("ExpenseForecastCategoryRequired"));
    }
}
