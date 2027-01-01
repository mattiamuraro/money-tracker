using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Payments.UpdatePayment;

/// <summary>
/// Validator for UpdatePaymentCommand
/// </summary>
public class UpdatePaymentCommandValidator : AbstractValidator<UpdatePaymentCommand>
{
    public UpdatePaymentCommandValidator()
    {
        RuleFor(x => x.PaymentId)
            .NotEmpty()
            .WithMessage(_ => Messages.Get("PaymentIdRequired"));

        RuleFor(x => x.Description)
            .MaximumLength(100)
            .WithMessage(_ => Messages.Get("DescriptionTooLong"))
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.PaymentCategoryId)
            .NotEqual(Guid.Empty)
            .WithMessage(_ => Messages.Get("PaymentCategoryRequired"))
            .When(x => x.PaymentCategoryId.HasValue);

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage(_ => Messages.Get("AmountMustBePositive"))
            .PrecisionScale(18, 2, true)
            .WithMessage(_ => Messages.Get("AmountMaxTwoDecimals"))
            .When(x => x.Amount.HasValue);
    }
}
