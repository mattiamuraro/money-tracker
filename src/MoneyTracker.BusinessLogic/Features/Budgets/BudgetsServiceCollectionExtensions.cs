using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Features.Budgets.CreateBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.DeleteBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.GetBudgets;
using MoneyTracker.BusinessLogic.Features.Budgets.RestoreBudget;
using MoneyTracker.BusinessLogic.Features.Budgets.UpdateBudget;

namespace MoneyTracker.BusinessLogic.Features.Budgets;

internal static class BudgetsServiceCollectionExtensions
{
    internal static IServiceCollection AddBudgetsFeatureServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services = CreateBudgetRegistration.RegisterServices(services);
        services = UpdateBudgetRegistration.RegisterServices(services);
        services = DeleteBudgetRegistration.RegisterServices(services);
        services = RestoreBudgetRegistration.RegisterServices(services);
        services = GetBudgetsRegistration.RegisterServices(services);

        return services;
    }
}
