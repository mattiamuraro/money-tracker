using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Budgets.Shared;
using MoneyTracker.BusinessLogic.Features.Forecasts.Shared;
using MoneyTracker.Data;
using MoneyTracker.Data.Base;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;

/// <summary>
/// Computes the projected liquid balance at an end date.
/// Transactions are not linked to accounts, so the projection works on the total:
/// balances are taken at the most recent balance date (end of day) and every movement
/// strictly after that date, up to the end date, is applied on top. Open receivables always count.
/// Forecast occurrences only exist inside the synchronization window: after it, recurrences are
/// computed on the fly from the active definitions. Monthly budgets add the generic spending still
/// expected: what their categories have not consumed yet (see <see cref="BudgetReserveCalculator"/>).
/// </summary>
public class GetBalanceProjectionQueryHandler(MoneyTrackerDbContext dbContext, TimeProvider timeProvider)
    : IHandler<GetBalanceProjectionQuery, BalanceProjectionDto>
{
    public async Task<BalanceProjectionDto> Handle(GetBalanceProjectionQuery request, CancellationToken cancellationToken)
    {
        var endDate = request.EndDate;
        var windowEnd = ForecastSynchronizationWindow.GetWindow(timeProvider).EndDate;
        var result = new BalanceProjectionDto
        {
            EndDate = endDate,
            ExceedsForecastWindow = endDate > windowEnd
        };

        var accounts = await dbContext.Accounts
            .AsNoTracking()
            .Where(a => a.AccountTypeId != AccountType.InvestmentId)
            .Select(a => new { a.AccountTypeId, a.Balance, a.BalanceDate })
            .ToListAsync(cancellationToken);

        if (accounts.Count == 0)
            return result;

        var referenceDate = accounts.Max(a => a.BalanceDate);
        result.AccountCount = accounts.Count;
        result.ReferenceDate = referenceDate;
        result.OldestBalanceDate = accounts.Min(a => a.BalanceDate);
        result.StartingBalance = accounts.Sum(a => AccountType.IsLiability(a.AccountTypeId) ? -a.Balance : a.Balance);

        if (endDate < referenceDate)
        {
            result.EndsBeforeReference = true;
            return result;
        }

        var from = referenceDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var to = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        result.RecordedIncome = await dbContext.Incomes
            .Where(x => x.Date >= from && x.Date < to)
            .SumAsync(x => x.Amount, cancellationToken);

        result.RecordedExpenses = await dbContext.Payments
            .Where(x => x.Date >= from && x.Date < to)
            .SumAsync(x => x.Amount, cancellationToken);

        var pending = await dbContext.ForecastOccurrences
            .Where(x => x.ForecastOccurrenceStatusId == ForecastOccurrenceStatus.PendingId
                && x.ExpectedDate > referenceDate
                && x.ExpectedDate <= endDate
                && x.ExpectedDate <= windowEnd)
            .Select(x => new { x.IsIncome, x.PaymentCategoryId, x.ExpectedDate, x.Amount })
            .ToListAsync(cancellationToken);

        result.PendingIncome = pending.Where(p => p.IsIncome).Sum(p => p.Amount);
        result.PendingExpenses = pending.Where(p => !p.IsIncome).Sum(p => p.Amount);

        var forecastExpenses = pending
            .Where(p => !p.IsIncome && p.PaymentCategoryId is not null)
            .Select(p => new CategoryAmount(p.PaymentCategoryId!.Value, p.ExpectedDate, p.Amount))
            .ToList();

        if (endDate > windowEnd)
        {
            var estimateStart = DateOnly.FromDayNumber(Math.Max(windowEnd.DayNumber, referenceDate.DayNumber) + 1);
            result.PendingIncome += EstimateRecurrences(
                await LoadActiveDefinitions(dbContext.ForecastIncomes, estimateStart, endDate, cancellationToken), estimateStart, endDate);

            foreach (var definition in await LoadActiveDefinitions(dbContext.ForecastExpenses, estimateStart, endDate, cancellationToken))
            {
                foreach (var date in definition.GetRecurrences(estimateStart, endDate))
                {
                    result.PendingExpenses += definition.Amount;
                    forecastExpenses.Add(new CategoryAmount(definition.PaymentCategoryId, date, definition.Amount));
                }
            }
        }

        await AddBudgetReserve(result, referenceDate, endDate, forecastExpenses, cancellationToken);

        result.OpenReceivables = await dbContext.Receivables
            .Where(x => x.ClosedDate == null && x.StartDate <= endDate)
            .SumAsync(x => x.Amount, cancellationToken);

        result.ProjectedBalance = result.StartingBalance
            + result.RecordedIncome - result.RecordedExpenses
            + result.PendingIncome - result.PendingExpenses
            + result.OpenReceivables
            - result.BudgetReserve;

        return result;
    }

    private async Task AddBudgetReserve(
        BalanceProjectionDto result,
        DateOnly referenceDate,
        DateOnly endDate,
        IReadOnlyCollection<CategoryAmount> forecastExpenses,
        CancellationToken cancellationToken)
    {
        var budgets = await dbContext.Budgets
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new
            {
                b.Id,
                b.Name,
                b.MonthlyAmount,
                CategoryIds = b.Categories.Select(c => c.PaymentCategoryId).ToList()
            })
            .ToListAsync(cancellationToken);

        if (budgets.Count == 0)
            return;

        // Budgets work on whole months: payments made earlier in the first month erode it as well.
        var firstDay = referenceDate.AddDays(1);
        var from = new DateTime(firstDay.Year, firstDay.Month, 1);
        var to = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var categoryIds = budgets.SelectMany(b => b.CategoryIds).Distinct().ToList();

        var recorded = (await dbContext.Payments
                .Where(p => p.Date >= from && p.Date < to && categoryIds.Contains(p.PaymentCategoryId))
                .Select(p => new { p.PaymentCategoryId, p.Date, p.Amount })
                .ToListAsync(cancellationToken))
            .Select(x => new CategoryAmount(x.PaymentCategoryId, DateOnly.FromDateTime(x.Date), x.Amount))
            .ToList();

        var reserves = BudgetReserveCalculator.Calculate(
            budgets.Select(b => new BudgetDefinition(b.Id, b.Name, b.MonthlyAmount, b.CategoryIds)),
            referenceDate,
            endDate,
            recorded,
            forecastExpenses);

        result.Budgets = reserves
            .Select(r => new BudgetProjectionLineDto
            {
                BudgetId = r.BudgetId,
                Name = r.Name,
                Budgeted = r.Budgeted,
                Consumed = r.Consumed,
                Reserve = r.Reserve
            })
            .ToList();
        result.BudgetReserve = reserves.Sum(r => r.Reserve);
    }

    private static Task<List<TForecast>> LoadActiveDefinitions<TForecast>(
        DbSet<TForecast> definitions, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        where TForecast : BaseForecast =>
        definitions
            .AsNoTracking()
            .Include(x => x.ForecastRecurrenceRuleType)
            .Where(x => x.IsActive && x.RecurrenceStart <= endDate && (x.RecurrenceEnd == null || x.RecurrenceEnd >= startDate))
            .ToListAsync(cancellationToken);

    private static decimal EstimateRecurrences(IEnumerable<BaseForecast> definitions, DateOnly startDate, DateOnly endDate) =>
        definitions.Sum(d => d.GetRecurrences(startDate, endDate).Count * d.Amount);
}
