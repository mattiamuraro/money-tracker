using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Receivables.Shared;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Receivables.UpdateReceivable;

public class UpdateReceivableCommandHandler(
    IValidator<UpdateReceivableCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<UpdateReceivableCommand>
{
    public async Task Handle(UpdateReceivableCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var receivable = await dbContext.Receivables
            .FirstOrDefaultAsync(r => r.Id == command.Id, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("ReceivableNotFound", command.Id));

        if (receivable.ClosedDate is { } closed && closed < command.StartDate)
            throw new BadRequestException(LocalizedMessage.Of("ReceivableClosedBeforeStart"));

        receivable.Apply(command);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
