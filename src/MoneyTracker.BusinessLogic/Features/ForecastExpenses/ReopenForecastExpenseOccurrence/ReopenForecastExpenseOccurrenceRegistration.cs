using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.ForecastExpenses.ReopenForecastExpenseOccurrence;

internal static class ReopenForecastExpenseOccurrenceRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<ReopenForecastExpenseOccurrenceCommandHandler, ReopenForecastExpenseOccurrenceCommand>();

        return services;
    }
}
