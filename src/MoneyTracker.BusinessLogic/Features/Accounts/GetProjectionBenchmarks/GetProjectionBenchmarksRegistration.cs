using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;

internal static class GetProjectionBenchmarksRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetProjectionBenchmarksQueryHandler, GetProjectionBenchmarksQuery, List<ProjectionBenchmarkDto>>();

        return services;
    }
}
