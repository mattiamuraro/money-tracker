using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.DeleteProjectionBenchmark;

/// <summary>Removes a year target; it can be saved again at any time.</summary>
public class DeleteProjectionBenchmarkCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<DeleteProjectionBenchmarkCommand>
{
    public async Task Handle(DeleteProjectionBenchmarkCommand request, CancellationToken cancellationToken)
    {
        var benchmark = await dbContext.ProjectionBenchmarks
            .FirstOrDefaultAsync(b => b.Year == request.Year, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ProjectionBenchmarkNotFound", request.Year));

        dbContext.ProjectionBenchmarks.Remove(benchmark);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
