using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.PaymentCategories.CreateCategory
{
    /// <summary>
    /// Validator for CreateCategoryCommand
    /// </summary>
    public class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
    {
        public CreateCategoryCommandValidator()
        {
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
