using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Amazon.Shared;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Amazon.GetAmazonReconciliation;

/// <summary>
/// Pending charges with their products and a category suggestion, the unlinked Amazon card payments
/// from <see cref="PaymentWindowBefore"/> days before the first pending charge to
/// <see cref="PaymentWindowAfter"/> days after the last one (wide enough to pair by hand what the
/// automatic match misses), and the automatic pairs. Without pending charges there is nothing to show.
/// </summary>
public class GetAmazonReconciliationQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<GetAmazonReconciliationQuery, AmazonReconciliationDto>
{
    public const int PaymentWindowBefore = 15;
    public const int PaymentWindowAfter = 20;

    public async Task<AmazonReconciliationDto> Handle(GetAmazonReconciliationQuery request, CancellationToken cancellationToken)
    {
        var charges = await AmazonPendingCharges.Query(dbContext)
            .AsNoTracking()
            .OrderBy(c => c.ChargeDate)
            .ThenBy(c => c.AmazonOrder.OrderNumber)
            .ThenBy(c => c.Sequence)
            .Select(c => new AmazonChargeDto
            {
                Id = c.Id,
                OrderNumber = c.AmazonOrder.OrderNumber,
                ChargeDate = c.ChargeDate,
                Amount = c.Amount,
                PaymentMethod = c.PaymentMethod,
                Items = c.AmazonOrder.Items
                    .OrderBy(i => i.Title)
                    .Select(i => new AmazonOrderItemDto { Title = i.Title, Quantity = i.Quantity, Price = i.Price })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var result = new AmazonReconciliationDto { Charges = charges };
        if (charges.Count == 0)
            return result;

        var from = charges.Min(c => c.ChargeDate).AddDays(-PaymentWindowBefore).ToDateTime(TimeOnly.MinValue);
        var to = charges.Max(c => c.ChargeDate).AddDays(PaymentWindowAfter + 1).ToDateTime(TimeOnly.MinValue);

        var payments = await AmazonPendingCharges.UnlinkedAmazonPayments(dbContext)
            .AsNoTracking()
            .Where(p => p.Date >= from && p.Date < to)
            .OrderBy(p => p.Date)
            .ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Id,
                p.Description,
                p.Date,
                p.Amount,
                p.PaymentCategoryId,
                Category = p.PaymentCategory.Name,
            })
            .ToListAsync(cancellationToken);

        result.Payments = payments
            .Select(p => new AmazonCardPaymentDto
            {
                Id = p.Id,
                Description = p.Description,
                Date = DateOnly.FromDateTime(p.Date),
                Amount = p.Amount,
                PaymentCategoryId = p.PaymentCategoryId,
                Category = p.Category,
            })
            .ToList();

        result.Matches = AmazonChargeMatcher
            .Match(
                charges.Select(c => new MatchableCharge(c.Id, c.ChargeDate, c.Amount)).ToList(),
                result.Payments.Select(p => new MatchablePayment(p.Id, p.Date, p.Amount)).ToList())
            .Select(m => new AmazonMatchDto { ChargeId = m.ChargeId, PaymentId = m.PaymentId, IsUncertain = m.IsUncertain })
            .ToList();

        var learned = await LoadLearnedProductsAsync(cancellationToken);
        foreach (var charge in charges)
            charge.SuggestedCategoryId = AmazonCategorySuggester.Suggest(charge.Items.Select(i => i.Title), learned);

        return result;
    }

    /// <summary>Products of the reconciled charges with the category of their (still existing) payment.</summary>
    private async Task<List<LearnedProduct>> LoadLearnedProductsAsync(CancellationToken cancellationToken)
    {
        var rows = await (
            from charge in dbContext.AmazonCharges
            join payment in dbContext.Payments on charge.PaymentId equals (Guid?)payment.Id
            from item in charge.AmazonOrder.Items
            select new { item.Title, payment.PaymentCategoryId })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.Select(r => new LearnedProduct(r.Title, r.PaymentCategoryId)).ToList();
    }
}
