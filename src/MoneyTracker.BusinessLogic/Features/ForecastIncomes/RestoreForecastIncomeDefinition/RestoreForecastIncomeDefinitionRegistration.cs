using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.ForecastIncomes.RestoreForecastIncomeDefinition;

internal static class RestoreForecastIncomeDefinitionRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<RestoreForecastIncomeDefinitionCommandHandler, RestoreForecastIncomeDefinitionCommand>();

        return services;
    }
}
