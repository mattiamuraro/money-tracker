using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Amazon.Shared;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;

/// <summary>
/// Links payments to the Amazon charges that explain them, sets the categories the user chose and,
/// on request, rewrites the description of linked payments with the products bought. Charges must
/// still be pending and payments must not be explained by another charge. Everything is saved in a
/// single transaction; the result carries what is needed to undo it.
/// </summary>
public class ApplyAmazonReconciliationCommandHandler(
    IValidator<ApplyAmazonReconciliationCommand> validator,
    MoneyTrackerDbContext dbContext,
    TimeProvider timeProvider)
    : IHandler<ApplyAmazonReconciliationCommand, ApplyAmazonReconciliationResult>
{
    public async Task<ApplyAmazonReconciliationResult> Handle(ApplyAmazonReconciliationCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var paymentIds = command.Assignments.Select(a => a.PaymentId).ToList();
        var payments = await dbContext.Payments
            .Where(p => paymentIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);
        var missingPayment = paymentIds.FirstOrDefault(id => !payments.ContainsKey(id));
        if (missingPayment != Guid.Empty)
            throw new EntityNotFoundException(LocalizedMessage.Of("PaymentNotFound", missingPayment));

        var alreadyLinked = await dbContext.AmazonCharges
            .AnyAsync(c => c.PaymentId != null && paymentIds.Contains(c.PaymentId.Value), cancellationToken);
        if (alreadyLinked)
            throw new ConflictException(LocalizedMessage.Of("AmazonPaymentAlreadyReconciled"));

        var chargeIds = command.Assignments
            .Where(a => a.ChargeId.HasValue)
            .Select(a => a.ChargeId!.Value)
            .Concat(command.IgnoredChargeIds)
            .ToList();
        var charges = await AmazonPendingCharges.Query(dbContext)
            .Include(c => c.AmazonOrder)
            .ThenInclude(o => o.Items)
            .Where(c => chargeIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        if (charges.Count != chargeIds.Count)
            throw new ConflictException(LocalizedMessage.Of("AmazonChargeNotPending"));

        var categoryIds = command.Assignments
            .Where(a => a.CategoryId.HasValue)
            .Select(a => a.CategoryId!.Value)
            .Distinct()
            .ToList();
        var existingCategories = await dbContext.PaymentCategories
            .CountAsync(c => categoryIds.Contains(c.Id), cancellationToken);
        if (existingCategories != categoryIds.Count)
            throw new BadRequestException(LocalizedMessage.Of("AmazonCategoryNotFound"));

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var result = new ApplyAmazonReconciliationResult();

        foreach (var assignment in command.Assignments)
        {
            var payment = payments[assignment.PaymentId];
            result.Undo.Payments.Add(new AmazonPaymentSnapshot
            {
                PaymentId = payment.Id,
                PaymentCategoryId = payment.PaymentCategoryId,
                Description = payment.Description,
            });

            if (assignment.CategoryId is Guid categoryId && categoryId != payment.PaymentCategoryId)
            {
                payment.PaymentCategoryId = categoryId;
                result.CategoriesChanged++;
            }

            if (assignment.ChargeId is not Guid chargeId)
                continue;

            var charge = charges[chargeId];
            charge.PaymentId = payment.Id;
            charge.ReconciledAt = now;
            result.Linked++;
            result.Undo.LinkedChargeIds.Add(charge.Id);

            if (command.UpdateDescriptions && charge.AmazonOrder.Items.Count > 0)
                payment.Description = AmazonText.BuildDescription(Titles(charge.AmazonOrder));
        }

        foreach (var chargeId in command.IgnoredChargeIds)
        {
            charges[chargeId].IsIgnored = true;
            result.Ignored++;
            result.Undo.IgnoredChargeIds.Add(chargeId);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    /// <summary>Products of the order, most expensive first (the one that best explains the charge).</summary>
    private static List<string> Titles(AmazonOrder order) =>
        order.Items
            .OrderByDescending(i => (i.Price ?? 0) * i.Quantity)
            .ThenBy(i => i.Title)
            .Select(i => i.Title)
            .ToList();
}
