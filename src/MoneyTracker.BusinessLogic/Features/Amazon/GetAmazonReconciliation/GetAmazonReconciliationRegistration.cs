using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Amazon.GetAmazonReconciliation;

internal static class GetAmazonReconciliationRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetAmazonReconciliationQueryHandler, GetAmazonReconciliationQuery, AmazonReconciliationDto>();

        return services;
    }
}
