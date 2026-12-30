using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;

internal static class GetBalanceProjectionRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetBalanceProjectionQueryHandler, GetBalanceProjectionQuery, BalanceProjectionDto>();

        return services;
    }
}
