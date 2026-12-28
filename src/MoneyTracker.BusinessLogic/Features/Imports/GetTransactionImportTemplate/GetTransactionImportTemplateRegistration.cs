using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Imports.GetTransactionImportTemplate;

internal static class GetTransactionImportTemplateRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetTransactionImportTemplateQueryHandler, GetTransactionImportTemplateQuery, byte[]>();

        return services;
    }
}
