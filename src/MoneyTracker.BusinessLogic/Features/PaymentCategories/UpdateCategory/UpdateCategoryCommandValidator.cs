using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.PaymentCategories.UpdateCategory
{
    /// <summary>
    /// Validator for UpdateCategoryCommand
    /// </summary>
    public class UpdateCategoryCommandValidator : AbstractValidator<UpdateCategoryCommand>
    {
        public UpdateCategoryCommandValidator()
        {
            RuleFor(x => x.Id)
                .NotEmpty().WithMessage(_ => Messages.Get("CategoryIdRequired"));

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage(_ => Messages.Get("CategoryNameRequired"))
                .MaximumLength(50).WithMessage(_ => Messages.Get("CategoryNameTooLong"));

            RuleFor(x => x.Code)
                .NotEmpty().WithMessage(_ => Messages.Get("CategoryCodeRequired"))
                .MaximumLength(5).WithMessage(_ => Messages.Get("CategoryCodeTooLong"))
                .Matches(@"^[A-Z0-9]+$").WithMessage(_ => Messages.Get("CategoryCodeFormat"));
        }
    }
}
