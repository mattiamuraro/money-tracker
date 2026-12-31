using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Accounts.DeleteProjectionBenchmark;

internal static class DeleteProjectionBenchmarkRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<DeleteProjectionBenchmarkCommandHandler, DeleteProjectionBenchmarkCommand>();

        return services;
    }
}
