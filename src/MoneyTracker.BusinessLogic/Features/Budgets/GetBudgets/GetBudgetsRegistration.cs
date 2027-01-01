using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Budgets.GetBudgets;

internal static class GetBudgetsRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<GetBudgetsQueryHandler, GetBudgetsQuery, List<BudgetDto>>();

        return services;
    }
}
