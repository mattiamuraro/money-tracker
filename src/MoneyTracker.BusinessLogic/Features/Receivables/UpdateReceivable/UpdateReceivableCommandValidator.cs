using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Receivables.Shared;

namespace MoneyTracker.BusinessLogic.Features.Receivables.UpdateReceivable;

public class UpdateReceivableCommandValidator : ReceivableInputValidator<UpdateReceivableCommand>
{
    public UpdateReceivableCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage(_ => Messages.Get("ReceivableIdRequired"));
    }
}
