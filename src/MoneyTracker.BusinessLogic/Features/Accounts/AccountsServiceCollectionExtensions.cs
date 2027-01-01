using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Features.Accounts.CreateAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.DeleteAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.DeleteProjectionBenchmark;
using MoneyTracker.BusinessLogic.Features.Accounts.GetAccounts;
using MoneyTracker.BusinessLogic.Features.Accounts.GetAccountTypes;
using MoneyTracker.BusinessLogic.Features.Accounts.GetBalanceProjection;
using MoneyTracker.BusinessLogic.Features.Accounts.GetProjectionBenchmarks;
using MoneyTracker.BusinessLogic.Features.Accounts.RestoreAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.SaveProjectionBenchmark;
using MoneyTracker.BusinessLogic.Features.Accounts.UpdateAccount;

namespace MoneyTracker.BusinessLogic.Features.Accounts;

internal static class AccountsServiceCollectionExtensions
{
    internal static IServiceCollection AddAccountsFeatureServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services = CreateAccountRegistration.RegisterServices(services);
        services = UpdateAccountRegistration.RegisterServices(services);
        services = DeleteAccountRegistration.RegisterServices(services);
        services = RestoreAccountRegistration.RegisterServices(services);
        services = GetAccountsRegistration.RegisterServices(services);
        services = GetAccountTypesRegistration.RegisterServices(services);
        services = GetBalanceProjectionRegistration.RegisterServices(services);
        services = GetProjectionBenchmarksRegistration.RegisterServices(services);
        services = SaveProjectionBenchmarkRegistration.RegisterServices(services);
        services = DeleteProjectionBenchmarkRegistration.RegisterServices(services);

        return services;
    }
}
