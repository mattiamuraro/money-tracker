using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Amazon.Shared;

/// <summary>Queries shared by the Amazon reconciliation slices.</summary>
public static class AmazonPendingCharges
{
    /// <summary>
    /// Charges still to reconcile: not ignored and not linked to a payment, or linked to a payment
    /// that has since been deleted.
    /// </summary>
    public static IQueryable<AmazonCharge> Query(MoneyTrackerDbContext dbContext) =>
        dbContext.AmazonCharges.Where(c =>
            !c.IsIgnored
            && (c.PaymentId == null || !dbContext.Payments.Any(p => p.Id == c.PaymentId)));

    /// <summary>Card payments with "Amazon" in the description that no charge explains yet.</summary>
    public static IQueryable<Payment> UnlinkedAmazonPayments(MoneyTrackerDbContext dbContext) =>
        dbContext.Payments.Where(p =>
            (p.DescriptionNormalized.Contains("AMAZON") || p.DescriptionNormalized.Contains("AMZN"))
            && !dbContext.AmazonCharges.Any(c => c.PaymentId == p.Id));
}
