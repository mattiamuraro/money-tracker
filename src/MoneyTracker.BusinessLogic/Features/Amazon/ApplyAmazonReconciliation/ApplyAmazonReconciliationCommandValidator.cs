using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;

public class ApplyAmazonReconciliationCommandValidator : AbstractValidator<ApplyAmazonReconciliationCommand>
{
    public const int MaxItems = 2000;

    public ApplyAmazonReconciliationCommandValidator()
    {
        RuleFor(x => x)
            .Must(x => x.Assignments.Count > 0 || x.IgnoredChargeIds.Count > 0)
            .WithMessage(_ => Messages.Get("AmazonReconciliationEmpty"))
            .Must(x => x.Assignments.Count + x.IgnoredChargeIds.Count <= MaxItems)
            .WithMessage(_ => Messages.Get("AmazonImportTooLarge", MaxItems));

        RuleFor(x => x.Assignments)
            .Must(a => a.All(x => x.PaymentId != Guid.Empty && x.ChargeId != Guid.Empty && x.CategoryId != Guid.Empty))
            .WithMessage(_ => Messages.Get("AmazonReconciliationInvalid"))
            .Must(a => a.Select(x => x.PaymentId).Distinct().Count() == a.Count)
            .WithMessage(_ => Messages.Get("AmazonReconciliationDuplicate"))
            .Must(a => a.Where(x => x.ChargeId.HasValue).Select(x => x.ChargeId).Distinct().Count() == a.Count(x => x.ChargeId.HasValue))
            .WithMessage(_ => Messages.Get("AmazonReconciliationDuplicate"));

        RuleFor(x => x)
            .Must(x => x.IgnoredChargeIds.Distinct().Count() == x.IgnoredChargeIds.Count
                && !x.IgnoredChargeIds.Any(id => id == Guid.Empty || x.Assignments.Any(a => a.ChargeId == id)))
            .WithMessage(_ => Messages.Get("AmazonReconciliationDuplicate"));
    }
}
