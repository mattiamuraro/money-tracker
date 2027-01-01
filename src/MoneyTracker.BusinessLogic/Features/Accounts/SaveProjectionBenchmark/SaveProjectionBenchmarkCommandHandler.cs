using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Common.Time;
using MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;
using MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.SaveProjectionBenchmark;

/// <summary>
/// Freezes the projection at the end of the target year as that year's benchmark, replacing any
/// previous one. The target is the current year, or the next one when saving in December: a target
/// saved at the turn of the year covers the twelve months ahead.
/// </summary>
public class SaveProjectionBenchmarkCommandHandler(
    MoneyTrackerDbContext dbContext,
    IHandler<GetBalanceProjectionQuery, BalanceProjectionDto> projectionHandler,
    TimeProvider timeProvider)
    : IHandler<SaveProjectionBenchmarkCommand, ProjectionBenchmarkDto>
{
    public async Task<ProjectionBenchmarkDto> Handle(SaveProjectionBenchmarkCommand request, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetLocalToday();
        var year = TargetYear(today);
        var targetDate = new DateOnly(year, 12, 31);

        var projection = await projectionHandler.Handle(
            new GetBalanceProjectionQuery(targetDate, request.UseInvestedAmount), cancellationToken);

        if (projection.ProjectedBalance is not decimal projectedBalance)
            throw new BadRequestException(LocalizedMessage.Of("ProjectionBenchmarkUnavailable"));

        var benchmark = await dbContext.ProjectionBenchmarks
            .FirstOrDefaultAsync(b => b.Year == year, cancellationToken);

        if (benchmark is null)
        {
            benchmark = new ProjectionBenchmark { Id = Guid.CreateVersion7(), Year = year };
            dbContext.ProjectionBenchmarks.Add(benchmark);
        }

        benchmark.TargetDate = targetDate;
        benchmark.SavedOn = today;
        benchmark.ReferenceDate = projection.ReferenceDate;
        benchmark.StartingBalance = projection.StartingBalance;
        benchmark.OpenReceivables = projection.OpenReceivables;
        benchmark.Investments = projection.Investments;
        benchmark.InvestmentsAtInvestedAmount = projection.InvestmentsAtInvestedAmount;
        benchmark.RecordedIncome = projection.RecordedIncome;
        benchmark.RecordedExpenses = projection.RecordedExpenses;
        benchmark.PendingIncome = projection.PendingIncome;
        benchmark.PendingExpenses = projection.PendingExpenses;
        benchmark.BudgetReserve = projection.BudgetReserve;
        benchmark.ProjectedBalance = projectedBalance;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ProjectionBenchmarkDto.From(benchmark);
    }

    /// <summary>The current year, or the next one from December on.</summary>
    public static int TargetYear(DateOnly today) => today.Month == 12 ? today.Year + 1 : today.Year;
}
