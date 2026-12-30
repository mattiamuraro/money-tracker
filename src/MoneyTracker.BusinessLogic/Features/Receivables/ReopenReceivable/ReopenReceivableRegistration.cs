using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Receivables.ReopenReceivable;

internal static class ReopenReceivableRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<ReopenReceivableCommandHandler, ReopenReceivableCommand>();

        return services;
    }
}
