using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Payments.CreatePayment;

/// <summary>
/// Validator for CreatePaymentCommand
/// </summary>
public class CreatePaymentCommandValidator : AbstractValidator<CreatePaymentCommand>
{
    public CreatePaymentCommandValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("DescriptionRequired"))
            .MaximumLength(100)
            .WithMessage(_ => Messages.Get("DescriptionTooLong"));

        RuleFor(x => x.Amount)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("AmountRequired"))
            .GreaterThan(0)
            .WithMessage(_ => Messages.Get("AmountMustBePositive"))
            .PrecisionScale(18, 2, true)
            .WithMessage(_ => Messages.Get("AmountMaxTwoDecimals"));

        RuleFor(x => x.Date)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("DateRequired"));

        RuleFor(x => x.PaymentCategoryId)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("PaymentCategoryRequired"));

        RuleFor(x => x.IsOneShot)
            .NotNull()
            .WithMessage(_ => Messages.Get("IsOneShotRequired"));

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(256)
            .WithMessage(_ => Messages.Get("IdempotencyKeyTooLong"))
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
