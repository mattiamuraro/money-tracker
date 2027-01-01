using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Amazon.UndoAmazonReconciliation;

/// <summary>
/// Puts back category and description of the payments, unlinks the charges and makes the ignored
/// ones pending again. Payments or charges deleted in the meantime are skipped; categories deleted in
/// the meantime are not restored.
/// </summary>
public class UndoAmazonReconciliationCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<UndoAmazonReconciliationCommand>
{
    public async Task Handle(UndoAmazonReconciliationCommand command, CancellationToken cancellationToken)
    {
        var undo = command.Undo;
        var snapshots = undo.Payments.GroupBy(p => p.PaymentId).ToDictionary(g => g.Key, g => g.First());
        var paymentIds = snapshots.Keys.ToList();

        var payments = await dbContext.Payments
            .Where(p => paymentIds.Contains(p.Id))
            .ToListAsync(cancellationToken);
        var categoryIds = snapshots.Values.Select(s => s.PaymentCategoryId).Distinct().ToList();
        var categories = await dbContext.PaymentCategories
            .Where(c => categoryIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        foreach (var payment in payments)
        {
            var snapshot = snapshots[payment.Id];
            if (categories.Contains(snapshot.PaymentCategoryId))
                payment.PaymentCategoryId = snapshot.PaymentCategoryId;
            if (!string.IsNullOrWhiteSpace(snapshot.Description))
                payment.Description = snapshot.Description.Length <= 100 ? snapshot.Description : snapshot.Description[..100];
        }

        var linked = await dbContext.AmazonCharges
            .Where(c => undo.LinkedChargeIds.Contains(c.Id) && c.PaymentId != null && paymentIds.Contains(c.PaymentId.Value))
            .ToListAsync(cancellationToken);
        foreach (var charge in linked)
        {
            charge.PaymentId = null;
            charge.ReconciledAt = null;
        }

        var ignored = await dbContext.AmazonCharges
            .Where(c => undo.IgnoredChargeIds.Contains(c.Id))
            .ToListAsync(cancellationToken);
        foreach (var charge in ignored)
            charge.IsIgnored = false;

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
