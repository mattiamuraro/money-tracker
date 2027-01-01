using FluentValidation;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Receivables.Shared;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Receivables.CreateReceivable;

public class CreateReceivableCommandHandler(
    IValidator<CreateReceivableCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<CreateReceivableCommand, Guid>
{
    public async Task<Guid> Handle(CreateReceivableCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var receivable = new Receivable
        {
            Id = Guid.CreateVersion7(),
            Description = string.Empty,
            Counterparty = string.Empty
        };
        receivable.Apply(command);

        dbContext.Receivables.Add(receivable);
        await dbContext.SaveChangesAsync(cancellationToken);

        return receivable.Id;
    }
}
