using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Accounts.CreateAccount;

internal static class CreateAccountRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<CreateAccountCommandHandler, CreateAccountCommand, Guid>();
        services.AddScoped<IValidator<CreateAccountCommand>, CreateAccountCommandValidator>();

        return services;
    }
}
