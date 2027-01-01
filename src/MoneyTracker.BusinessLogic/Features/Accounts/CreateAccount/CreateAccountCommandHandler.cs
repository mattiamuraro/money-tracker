using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Accounts.Shared;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Accounts.CreateAccount;

public class CreateAccountCommandHandler(
    IValidator<CreateAccountCommand> validator,
    MoneyTrackerDbContext dbContext)
    : IHandler<CreateAccountCommand, Guid>
{
    public async Task<Guid> Handle(CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        if (!await dbContext.AccountTypes.AnyAsync(t => t.Id == command.AccountTypeId, cancellationToken))
            throw new BadRequestException(LocalizedMessage.Of("AccountTypeNotFound", command.AccountTypeId));

        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            Name = string.Empty
        };
        account.Apply(command);

        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync(cancellationToken);

        return account.Id;
    }
}
