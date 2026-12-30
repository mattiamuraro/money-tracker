using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Receivables.GetReceivables;

internal static class GetReceivablesRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetReceivablesQueryHandler, GetReceivablesQuery, List<ReceivableDto>>();

        return services;
    }
}
