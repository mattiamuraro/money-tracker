using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Accounts;

internal static class AccountTestData
{
    internal static void SeedAccountTypes(MoneyTrackerDbContext db)
    {
        db.AccountTypes.AddRange(
            new AccountType { Id = AccountType.CheckingId, Name = "Checking account", Code = AccountType.Checking, OrderIndex = 1 },
            new AccountType { Id = AccountType.CreditCardId, Name = "Credit card", Code = AccountType.CreditCard, OrderIndex = 2 },
            new AccountType { Id = AccountType.CashId, Name = "Cash", Code = AccountType.Cash, OrderIndex = 3 },
            new AccountType { Id = AccountType.InvestmentId, Name = "Investments", Code = AccountType.Investment, OrderIndex = 5 });
        db.SaveChanges();
    }

    internal static Account Account(Guid typeId, decimal balance, DateOnly date, string name = "Account") => new()
    {
        Id = Guid.CreateVersion7(),
        Name = name,
        AccountTypeId = typeId,
        Balance = balance,
        BalanceDate = date
    };
}
