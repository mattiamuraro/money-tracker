using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;

internal static class ApplyAmazonReconciliationRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<ApplyAmazonReconciliationCommandHandler, ApplyAmazonReconciliationCommand, ApplyAmazonReconciliationResult>();
        services.AddScoped<IValidator<ApplyAmazonReconciliationCommand>, ApplyAmazonReconciliationCommandValidator>();

        return services;
    }
}
