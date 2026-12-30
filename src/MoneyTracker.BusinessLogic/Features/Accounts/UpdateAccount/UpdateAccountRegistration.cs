using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Accounts.UpdateAccount;

internal static class UpdateAccountRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<UpdateAccountCommandHandler, UpdateAccountCommand>();
        services.AddScoped<IValidator<UpdateAccountCommand>, UpdateAccountCommandValidator>();

        return services;
    }
}
