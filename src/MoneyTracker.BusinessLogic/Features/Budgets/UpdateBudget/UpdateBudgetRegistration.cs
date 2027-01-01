using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Budgets.UpdateBudget;

internal static class UpdateBudgetRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<UpdateBudgetCommandHandler, UpdateBudgetCommand>();
        services.AddScoped<IValidator<UpdateBudgetCommand>, UpdateBudgetCommandValidator>();

        return services;
    }
}
