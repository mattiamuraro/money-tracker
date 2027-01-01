using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.RestoreForecastExpenseDefinition;

internal static class RestoreForecastExpenseDefinitionRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<RestoreForecastExpenseDefinitionCommandHandler, RestoreForecastExpenseDefinitionCommand>();

        return services;
    }
}
