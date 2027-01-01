using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Receivables.CreateReceivable;

internal static class CreateReceivableRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHandlerWithLogging<CreateReceivableCommandHandler, CreateReceivableCommand, Guid>();
        services.AddScoped<IValidator<CreateReceivableCommand>, CreateReceivableCommandValidator>();

        return services;
    }
}
