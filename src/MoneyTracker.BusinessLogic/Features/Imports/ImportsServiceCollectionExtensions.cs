using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Features.Imports.GetTransactionImportTemplate;
using MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;
using MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;

namespace MoneyTracker.BusinessLogic.Features.Imports;

internal static class ImportsServiceCollectionExtensions
{
    internal static IServiceCollection AddImportsFeatureServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services = GetTransactionImportTemplateRegistration.RegisterServices(services);
        services = PreviewTransactionImportRegistration.RegisterServices(services);
        services = ImportTransactionsRegistration.RegisterServices(services);

        return services;
    }
}
