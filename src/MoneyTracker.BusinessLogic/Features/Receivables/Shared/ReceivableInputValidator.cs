using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Receivables.Shared;

public abstract class ReceivableInputValidator<T> : AbstractValidator<T>
    where T : ReceivableInput
{
    protected ReceivableInputValidator()
    {
        RuleFor(x => x.Description)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage(_ => Messages.Get("ReceivableDescriptionRequired"))
            .MaximumLength(100).WithMessage(_ => Messages.Get("ReceivableDescriptionTooLong"));

        RuleFor(x => x.Counterparty)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage(_ => Messages.Get("ReceivableCounterpartyRequired"))
            .MaximumLength(100).WithMessage(_ => Messages.Get("ReceivableCounterpartyTooLong"));

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage(_ => Messages.Get("ReceivableAmountPositive"));

        RuleFor(x => x.StartDate)
            .NotEmpty().WithMessage(_ => Messages.Get("ReceivableStartDateRequired"));

        RuleFor(x => x.ExpectedCloseDate)
            .Must((input, close) => close is null || close.Value >= input.StartDate)
            .WithMessage(_ => Messages.Get("ReceivableCloseBeforeStart"));
    }
}
