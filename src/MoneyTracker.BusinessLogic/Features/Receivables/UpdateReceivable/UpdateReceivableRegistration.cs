using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MoneyTracker.BusinessLogic.Common.Extensions;

namespace MoneyTracker.BusinessLogic.Features.Receivables.UpdateReceivable;

internal static class UpdateReceivableRegistration
{
    internal static IServiceCollection RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddVoidHandlerWithLogging<UpdateReceivableCommandHandler, UpdateReceivableCommand>();
        services.AddScoped<IValidator<UpdateReceivableCommand>, UpdateReceivableCommandValidator>();

        return services;
    }
}
