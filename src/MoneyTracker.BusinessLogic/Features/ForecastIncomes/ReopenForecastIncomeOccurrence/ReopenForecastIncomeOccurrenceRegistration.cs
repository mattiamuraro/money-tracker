using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.ForecastIncomes.ReopenForecastIncomeOccurrence;

internal static class ReopenForecastIncomeOccurrenceRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<ReopenForecastIncomeOccurrenceCommandHandler, ReopenForecastIncomeOccurrenceCommand>();

        return services;
    }
}
