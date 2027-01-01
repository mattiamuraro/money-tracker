using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Budgets.CreateBudget;

internal static class CreateBudgetRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<CreateBudgetCommandHandler, CreateBudgetCommand, Guid>();
        services.AddScoped<IValidator<CreateBudgetCommand>, CreateBudgetCommandValidator>();

        return services;
    }
}
