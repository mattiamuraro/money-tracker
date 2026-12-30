using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data;

namespace MoneyTracker.BusinessLogic.Features.Accounts.Shared;

/// <summary>
/// Rules shared by create and update: only checking accounts can be overdrawn,
/// the invested amount belongs to investment accounts only.
/// </summary>
public abstract class AccountInputValidator<T> : AbstractValidator<T>
    where T : AccountInput
{
    protected AccountInputValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage(_ => Messages.Get("AccountNameRequired"))
            .MaximumLength(100).WithMessage(_ => Messages.Get("AccountNameTooLong"));

        RuleFor(x => x.AccountTypeId)
            .NotEmpty().WithMessage(_ => Messages.Get("AccountTypeRequired"));

        RuleFor(x => x.BalanceDate)
            .NotEmpty().WithMessage(_ => Messages.Get("AccountBalanceDateRequired"));

        RuleFor(x => x.Balance)
            .GreaterThanOrEqualTo(0)
            .When(x => !AccountType.AllowsNegativeBalance(x.AccountTypeId))
            .WithMessage(_ => Messages.Get("AccountBalanceNegative"));

        RuleFor(x => x.InvestedAmount)
            .GreaterThanOrEqualTo(0)
            .When(x => x.InvestedAmount.HasValue)
            .WithMessage(_ => Messages.Get("AccountInvestedAmountNegative"));
    }
}
