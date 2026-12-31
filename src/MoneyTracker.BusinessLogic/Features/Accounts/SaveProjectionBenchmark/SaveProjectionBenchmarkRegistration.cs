using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;
using MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;

namespace MoneyTracker.BusinessLogic.Features.Accounts.SaveProjectionBenchmark;

internal static class SaveProjectionBenchmarkRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<SaveProjectionBenchmarkCommandHandler, SaveProjectionBenchmarkCommand, ProjectionBenchmarkDto>();

        return services;
    }
}
