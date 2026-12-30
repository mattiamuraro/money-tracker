using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Accounts.Shared;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.UpdateAccount;

public class UpdateAccountCommandHandler(
    IValidator<UpdateAccountCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<UpdateAccountCommand>
{
    public async Task Handle(UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        var account = await dbContext.Accounts
            .FirstOrDefaultAsync(a => a.Id == command.Id, cancellationToken)
            ?? throw new EntityNotFoundException(LocalizedMessage.Of("AccountNotFound", command.Id));

        if (!await dbContext.AccountTypes.AnyAsync(t => t.Id == command.AccountTypeId, cancellationToken))
            throw new BadRequestException(LocalizedMessage.Of("AccountTypeNotFound", command.AccountTypeId));

        account.Apply(command);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
