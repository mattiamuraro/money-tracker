using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;

/// <summary>Every saved year target, most recent year first.</summary>
public class GetProjectionBenchmarksQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<GetProjectionBenchmarksQuery, List<ProjectionBenchmarkDto>>
{
    public async Task<List<ProjectionBenchmarkDto>> Handle(GetProjectionBenchmarksQuery request, CancellationToken cancellationToken)
    {
        var benchmarks = await dbContext.ProjectionBenchmarks
            .AsNoTracking()
            .OrderByDescending(b => b.Year)
            .ToListAsync(cancellationToken);

        return benchmarks.Select(ProjectionBenchmarkDto.From).ToList();
    }
}
