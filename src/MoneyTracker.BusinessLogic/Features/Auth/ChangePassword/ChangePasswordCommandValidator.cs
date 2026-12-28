using FluentValidation;
using Microsoft.Extensions.Options;
using MoneyTracker.BusinessLogic.Features.Auth.Options;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Auth.ChangePassword;

public class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator() : this(Microsoft.Extensions.Options.Options.Create(new PasswordPolicyOptions()))
    {
    }

    public ChangePasswordCommandValidator(IOptions<PasswordPolicyOptions> passwordPolicyOptions)
    {
        ArgumentNullException.ThrowIfNull(passwordPolicyOptions);
        var options = passwordPolicyOptions.Value;

        RuleFor(x => x.UserId)
            .NotEqual(Guid.Empty).WithMessage(_ => Messages.Get("UserIdRequired"));

        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage(_ => Messages.Get("CurrentPasswordRequired"));

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage(_ => Messages.Get("NewPasswordRequired"))
            .MinimumLength(options.MinimumLength).WithMessage(_ => Messages.Get("PasswordTooShort", options.MinimumLength))
            .MaximumLength(options.MaximumLength).WithMessage(_ => Messages.Get("PasswordTooLong", options.MaximumLength))
            .Matches("[A-Z]").WithMessage(_ => Messages.Get("PasswordNeedsUppercase"))
            .Matches("[a-z]").WithMessage(_ => Messages.Get("PasswordNeedsLowercase"))
            .Matches("[0-9]").WithMessage(_ => Messages.Get("PasswordNeedsDigit"))
            .Matches("[^a-zA-Z0-9]").WithMessage(_ => Messages.Get("PasswordNeedsSpecialCharacter"))
            .Must(password => !options.BlockedPasswords.Contains(password, StringComparer.OrdinalIgnoreCase))
            .WithMessage(_ => Messages.Get("PasswordTooCommon"));

        RuleFor(x => x)
            .Must(command => !string.Equals(command.CurrentPassword, command.NewPassword, StringComparison.Ordinal))
            .WithMessage(_ => Messages.Get("NewPasswordSameAsCurrent"));
    }
}
