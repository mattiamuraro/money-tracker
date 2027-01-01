using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Receivables.GetReceivables;

/// <summary>
/// All receivables: open ones first, by expected close date (unknown last), then collected ones, most recent first.
/// </summary>
public class GetReceivablesQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<GetReceivablesQuery, List<ReceivableDto>>
{
    public async Task<List<ReceivableDto>> Handle(GetReceivablesQuery request, CancellationToken cancellationToken)
    {
        var receivables = await dbContext.Receivables
            .AsNoTracking()
            .Select(r => new ReceivableDto
            {
                Id = r.Id,
                Description = r.Description,
                Counterparty = r.Counterparty,
                Amount = r.Amount,
                StartDate = r.StartDate,
                ExpectedCloseDate = r.ExpectedCloseDate,
                ClosedDate = r.ClosedDate,
                ModifiedAt = r.ModifiedAt
            })
            .ToListAsync(cancellationToken);

        var open = receivables
            .Where(r => r.ClosedDate is null)
            .OrderBy(r => r.ExpectedCloseDate is null)
            .ThenBy(r => r.ExpectedCloseDate)
            .ThenBy(r => r.StartDate)
            .ThenBy(r => r.Id);
        var closed = receivables
            .Where(r => r.ClosedDate is not null)
            .OrderByDescending(r => r.ClosedDate)
            .ThenBy(r => r.Id);

        return [.. open, .. closed];
    }
}
