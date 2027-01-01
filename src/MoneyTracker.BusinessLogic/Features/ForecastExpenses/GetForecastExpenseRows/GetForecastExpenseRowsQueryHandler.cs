using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.GetForecastExpenseRows;

public class GetForecastExpenseRowsQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<GetForecastExpenseRowsQuery, List<ForecastExpenseDto>>
{
    public async Task<List<ForecastExpenseDto>> Handle(GetForecastExpenseRowsQuery query, CancellationToken cancellationToken)
    {
        if (query.EndDate < query.StartDate)
            throw new BadRequestException(LocalizedMessage.Of("EndDateBeforeStartDate"));

        if ((query.EndDate.ToDateTime(TimeOnly.MinValue) - query.StartDate.ToDateTime(TimeOnly.MinValue)).TotalDays > 366)
            throw new BadRequestException(LocalizedMessage.Of("DateRangeTooLong"));

        return await dbContext.ForecastOccurrences
            .AsNoTracking()
            .Where(x => !x.IsIncome
                && x.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.PendingId
                && x.ExpectedDate >= query.StartDate
                && x.ExpectedDate <= query.EndDate)
            .OrderBy(x => x.ExpectedDate)
            .ThenBy(x => x.Description)
            .ThenBy(x => x.Id)
            .Select(x => new ForecastExpenseDto
            {
                Id = x.Id,
                ForecastDefinitionId = x.ForecastDefinitionId,
                Description = x.Description,
                Amount = x.Amount,
                Date = x.ExpectedDate,
                PaymentCategoryId = x.PaymentCategoryId,
                Category = x.PaymentCategory != null ? x.PaymentCategory.Name : null
            })
            .ToListAsync(cancellationToken);
    }
}
