using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Accounts.Shared;

namespace MoneyTracker.BusinessLogic.Features.Accounts.UpdateAccount;

public class UpdateAccountCommandValidator : AccountInputValidator<UpdateAccountCommand>
{
    public UpdateAccountCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage(_ => Messages.Get("AccountIdRequired"));
    }
}
