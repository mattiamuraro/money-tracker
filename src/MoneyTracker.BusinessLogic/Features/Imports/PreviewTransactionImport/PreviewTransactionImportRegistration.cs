using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;

internal static class PreviewTransactionImportRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<PreviewTransactionImportQueryHandler, PreviewTransactionImportQuery, TransactionImportPreviewDto>();

        return services;
    }
}
