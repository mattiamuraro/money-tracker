using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Accounts.GetAccountTypes;

internal static class GetAccountTypesRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetAccountTypesQueryHandler, GetAccountTypesQuery, List<AccountTypeDto>>();

        return services;
    }
}
