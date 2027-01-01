using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Amazon.UndoAmazonReconciliation;

internal static class UndoAmazonReconciliationRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<UndoAmazonReconciliationCommandHandler, UndoAmazonReconciliationCommand>();

        return services;
    }
}
