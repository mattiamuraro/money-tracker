using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetAccounts;

internal static class GetAccountsRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetAccountsQueryHandler, GetAccountsQuery, List<AccountDto>>();

        return services;
    }
}
