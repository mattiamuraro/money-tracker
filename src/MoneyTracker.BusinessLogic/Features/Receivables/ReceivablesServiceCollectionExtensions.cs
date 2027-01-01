using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Features.Receivables.CloseReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.CreateReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.DeleteReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.GetReceivables;
using MoneyTracker.BusinessLogic.Features.Receivables.ReopenReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.RestoreReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.UpdateReceivable;

namespace MoneyTracker.BusinessLogic.Features.Receivables;

internal static class ReceivablesServiceCollectionExtensions
{
    internal static IServiceCollection AddReceivablesFeatureServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services = CreateReceivableRegistration.RegisterServices(services);
        services = UpdateReceivableRegistration.RegisterServices(services);
        services = DeleteReceivableRegistration.RegisterServices(services);
        services = RestoreReceivableRegistration.RegisterServices(services);
        services = CloseReceivableRegistration.RegisterServices(services);
        services = ReopenReceivableRegistration.RegisterServices(services);
        services = GetReceivablesRegistration.RegisterServices(services);

        return services;
    }
}
