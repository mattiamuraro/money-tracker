using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;

public class ImportAmazonChargesCommandValidator : AbstractValidator<ImportAmazonChargesCommand>
{
    public const int MaxCharges = 2000;
    public const int MaxOrders = 2000;
    public const int MaxItemsPerOrder = 50;
    private const string OrderNumberPattern = "^[A-Za-z0-9-]{3,40}$";

    public ImportAmazonChargesCommandValidator()
    {
        RuleFor(x => x.Charges)
            .NotEmpty().WithMessage(_ => Messages.Get("AmazonImportEmpty"))
            .Must(c => c.Count <= MaxCharges).WithMessage(_ => Messages.Get("AmazonImportTooLarge", MaxCharges));

        RuleFor(x => x.Orders)
            .Must(o => o.Count <= MaxOrders).WithMessage(_ => Messages.Get("AmazonImportTooLarge", MaxOrders));

        RuleForEach(x => x.Charges).ChildRules(charge =>
        {
            charge.RuleFor(c => c.OrderNumber)
                .Matches(OrderNumberPattern).WithMessage(c => Messages.Get("AmazonOrderNumberInvalid", c.OrderNumber));
            charge.RuleFor(c => c.Amount)
                .NotEqual(0).WithMessage(_ => Messages.Get("AmountMustBePositive"))
                .PrecisionScale(18, 2, true).WithMessage(_ => Messages.Get("AmountMaxTwoDecimals"));
            charge.RuleFor(c => c.Date)
                .Must(d => d.Year >= 2000).WithMessage(_ => Messages.Get("AmazonChargeDateInvalid"));
        });

        RuleForEach(x => x.Orders).ChildRules(order =>
        {
            order.RuleFor(o => o.OrderNumber)
                .Matches(OrderNumberPattern).WithMessage(o => Messages.Get("AmazonOrderNumberInvalid", o.OrderNumber));
            order.RuleFor(o => o.Items)
                .Must(i => i.Count <= MaxItemsPerOrder).WithMessage(_ => Messages.Get("AmazonImportTooLarge", MaxItemsPerOrder));
        });
    }
}
