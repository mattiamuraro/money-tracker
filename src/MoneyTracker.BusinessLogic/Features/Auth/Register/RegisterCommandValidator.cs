using FluentValidation;
using Microsoft.Extensions.Options;
using MoneyTracker.BusinessLogic.Features.Auth.Options;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Auth.Register;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator() : this(Microsoft.Extensions.Options.Options.Create(new PasswordPolicyOptions()))
    {
    }

    public RegisterCommandValidator(IOptions<PasswordPolicyOptions> passwordPolicyOptions)
    {
        ArgumentNullException.ThrowIfNull(passwordPolicyOptions);
        var options = passwordPolicyOptions.Value;

        RuleFor(x => x.Username)
            .NotEmpty().WithMessage(_ => Messages.Get("UsernameRequired"))
            .MaximumLength(50).WithMessage(_ => Messages.Get("UsernameTooLong"));

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage(_ => Messages.Get("PasswordRequired"))
            .MinimumLength(options.MinimumLength).WithMessage(_ => Messages.Get("PasswordTooShort", options.MinimumLength))
            .MaximumLength(options.MaximumLength).WithMessage(_ => Messages.Get("PasswordTooLong", options.MaximumLength))
            .Matches("[A-Z]").WithMessage(_ => Messages.Get("PasswordNeedsUppercase"))
            .Matches("[a-z]").WithMessage(_ => Messages.Get("PasswordNeedsLowercase"))
            .Matches("[0-9]").WithMessage(_ => Messages.Get("PasswordNeedsDigit"))
            .Matches("[^a-zA-Z0-9]").WithMessage(_ => Messages.Get("PasswordNeedsSpecialCharacter"))
            .Must(password => !options.BlockedPasswords.Contains(password, StringComparer.OrdinalIgnoreCase))
            .WithMessage(_ => Messages.Get("PasswordTooCommon"));
    }
}
