using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Auth.Login;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().WithMessage(_ => Messages.Get("UsernameRequired"));

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage(_ => Messages.Get("PasswordRequired"));
    }
}
