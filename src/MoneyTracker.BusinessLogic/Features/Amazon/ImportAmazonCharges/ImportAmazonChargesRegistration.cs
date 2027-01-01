using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;

internal static class ImportAmazonChargesRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<ImportAmazonChargesCommandHandler, ImportAmazonChargesCommand, ImportAmazonChargesResult>();
        services.AddScoped<IValidator<ImportAmazonChargesCommand>, ImportAmazonChargesCommandValidator>();

        return services;
    }
}
