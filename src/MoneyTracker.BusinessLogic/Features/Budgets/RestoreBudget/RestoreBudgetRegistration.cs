using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Budgets.RestoreBudget;

internal static class RestoreBudgetRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<RestoreBudgetCommandHandler, RestoreBudgetCommand>();

        return services;
    }
}
