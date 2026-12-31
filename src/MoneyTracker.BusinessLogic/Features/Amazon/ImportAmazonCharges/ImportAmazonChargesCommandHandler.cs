using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Amazon.Shared;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;

/// <summary>
/// Stores the exported Amazon charges and order products. A charge is recognised by order number,
/// date, amount and position among identical charges of the same order, so exports can overlap:
/// charges already known are left as they are (reconciled or not). The products of an order are
/// replaced by the latest export that lists any. Nothing is reconciled here.
/// </summary>
public class ImportAmazonChargesCommandHandler(
    IValidator<ImportAmazonChargesCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<ImportAmazonChargesCommand, ImportAmazonChargesResult>
{
    private const int TitleMaxLength = 300;
    private const int PaymentMethodMaxLength = 60;

    public async Task<ImportAmazonChargesResult> Handle(ImportAmazonChargesCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var charges = command.Charges.Where(c => c.Amount > 0).ToList();
        var result = new ImportAmazonChargesResult { RefundsSkipped = command.Charges.Count - charges.Count };

        var itemsByOrder = command.Orders
            .GroupBy(o => AmazonText.NormalizeOrderNumber(o.OrderNumber))
            .ToDictionary(g => g.Key, g => g.Last().Items);
        var orderNumbers = charges
            .Select(c => AmazonText.NormalizeOrderNumber(c.OrderNumber))
            .Concat(itemsByOrder.Keys)
            .Distinct()
            .ToList();

        var orders = await dbContext.AmazonOrders
            .Include(o => o.Items)
            .Include(o => o.Charges)
            .Where(o => orderNumbers.Contains(o.OrderNumber))
            .ToDictionaryAsync(o => o.OrderNumber, cancellationToken);

        foreach (var number in orderNumbers.Where(n => !orders.ContainsKey(n)))
        {
            var order = new AmazonOrder { Id = Guid.CreateVersion7(), OrderNumber = number };
            dbContext.AmazonOrders.Add(order);
            orders[number] = order;
        }

        foreach (var (number, items) in itemsByOrder)
            ReplaceItems(orders[number], items);

        // Identical charges of the same order in one export are told apart by their position.
        foreach (var group in charges.GroupBy(c => (Order: AmazonText.NormalizeOrderNumber(c.OrderNumber), c.Date, c.Amount)))
        {
            var order = orders[group.Key.Order];
            var sequence = 0;
            foreach (var input in group)
            {
                sequence++;
                if (order.Charges.Any(c => c.ChargeDate == group.Key.Date && c.Amount == group.Key.Amount && c.Sequence == sequence))
                {
                    result.AlreadyPresent++;
                    continue;
                }

                // Added through the set: a child with a preset key added to a tracked parent's
                // collection would be taken for an existing row.
                dbContext.AmazonCharges.Add(new AmazonCharge
                {
                    Id = Guid.CreateVersion7(),
                    AmazonOrderId = order.Id,
                    ChargeDate = group.Key.Date,
                    Amount = group.Key.Amount,
                    Sequence = sequence,
                    PaymentMethod = Truncate(input.PaymentMethod, PaymentMethodMaxLength),
                });
                result.Imported++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        result.Pending = await AmazonPendingCharges.Query(dbContext).CountAsync(cancellationToken);
        return result;
    }

    private void ReplaceItems(AmazonOrder order, List<AmazonOrderItemInput> items)
    {
        var cleaned = items
            .Select(i => new { Title = Truncate(i.Title, TitleMaxLength), i.Quantity, i.Price })
            .Where(i => i.Title is not null)
            .ToList();
        if (cleaned.Count == 0)
            return;

        foreach (var existing in order.Items.ToList())
        {
            order.Items.Remove(existing);
            dbContext.AmazonOrderItems.Remove(existing);
        }

        foreach (var item in cleaned)
        {
            dbContext.AmazonOrderItems.Add(new AmazonOrderItem
            {
                Id = Guid.CreateVersion7(),
                AmazonOrderId = order.Id,
                Title = item.Title!,
                Quantity = Math.Max(1, item.Quantity),
                Price = item.Price is > 0 ? Math.Round(item.Price.Value, 2) : null,
            });
        }
    }

    private static string? Truncate(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
