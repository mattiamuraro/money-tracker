using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;

internal static class ImportTransactionsRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<ImportTransactionsCommandHandler, ImportTransactionsCommand, TransactionImportResultDto>();

        return services;
    }
}
