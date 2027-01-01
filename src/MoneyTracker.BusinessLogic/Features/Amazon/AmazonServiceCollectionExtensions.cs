using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;
using MoneyTracker.BusinessLogic.Features.Amazon.GetAmazonReconciliation;
using MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;
using MoneyTracker.BusinessLogic.Features.Amazon.UndoAmazonReconciliation;

namespace MoneyTracker.BusinessLogic.Features.Amazon;

internal static class AmazonServiceCollectionExtensions
{
    internal static IServiceCollection AddAmazonFeatureServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services = ImportAmazonChargesRegistration.RegisterServices(services);
        services = GetAmazonReconciliationRegistration.RegisterServices(services);
        services = ApplyAmazonReconciliationRegistration.RegisterServices(services);
        services = UndoAmazonReconciliationRegistration.RegisterServices(services);

        return services;
    }
}
