using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Accounts.CreateAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.DeleteAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.GetAccounts;
using MoneyTracker.BusinessLogic.Features.Accounts.RestoreAccount;
using MoneyTracker.BusinessLogic.Features.Accounts.UpdateAccount;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Accounts;

public class AccountCommandHandlerTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    private static MoneyTrackerDbContext CreateDb()
    {
        var db = InMemoryDbContextFactory.Create();
        AccountTestData.SeedAccountTypes(db);
        return db;
    }

    private static Task<Guid> Create(MoneyTrackerDbContext db, CreateAccountCommand command) =>
        new CreateAccountCommandHandler(new CreateAccountCommandValidator(), db).Handle(command, CancellationToken.None);

    [Fact]
    public async Task Create_PersistsTrimmedAccount()
    {
        using var db = CreateDb();

        var id = await Create(db, new CreateAccountCommand
        {
            Name = "  Main bank  ",
            AccountTypeId = AccountType.CheckingId,
            Balance = -120.50m,
            BalanceDate = Today,
            InvestedAmount = 99m
        });

        var account = await db.Accounts.SingleAsync(a => a.Id == id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Main bank", account.Name);
        Assert.Equal(-120.50m, account.Balance);
        Assert.Null(account.InvestedAmount);
    }

    [Fact]
    public async Task Create_Investment_KeepsInvestedAmount()
    {
        using var db = CreateDb();

        var id = await Create(db, new CreateAccountCommand
        {
            Name = "ETF portfolio",
            AccountTypeId = AccountType.InvestmentId,
            Balance = 11000m,
            InvestedAmount = 10000m,
            BalanceDate = Today,
        });

        var account = await db.Accounts.SingleAsync(a => a.Id == id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(10000m, account.InvestedAmount);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000202")]
    [InlineData("00000000-0000-0000-0000-000000000203")]
    [InlineData("00000000-0000-0000-0000-000000000204")]
    public async Task Create_NegativeBalance_IsRejected_ForNonCheckingTypes(string typeId)
    {
        using var db = CreateDb();

        await Assert.ThrowsAsync<ValidationException>(() => Create(db, new CreateAccountCommand
        {
            Name = "Account",
            AccountTypeId = Guid.Parse(typeId),
            Balance = -1m,
            BalanceDate = Today
        }));
    }

    [Fact]
    public async Task Create_UnknownType_IsRejected()
    {
        using var db = CreateDb();

        await Assert.ThrowsAsync<BadRequestException>(() => Create(db, new CreateAccountCommand
        {
            Name = "Account",
            AccountTypeId = Guid.NewGuid(),
            Balance = 1m,
            BalanceDate = Today
        }));
    }

    [Fact]
    public async Task Update_ChangesBalance_AndMissingAccountThrows()
    {
        using var db = CreateDb();
        var account = AccountTestData.Account(AccountType.CashId, 50m, Today.AddDays(-10));
        db.Accounts.Add(account);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var handler = new UpdateAccountCommandHandler(new UpdateAccountCommandValidator(), db);

        await handler.Handle(new UpdateAccountCommand
        {
            Id = account.Id,
            Name = "Wallet",
            AccountTypeId = AccountType.CashId,
            Balance = 80m,
            BalanceDate = Today,
        }, CancellationToken.None);

        var updated = await db.Accounts.SingleAsync(a => a.Id == account.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Wallet", updated.Name);
        Assert.Equal(80m, updated.Balance);
        Assert.Equal(Today, updated.BalanceDate);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => handler.Handle(new UpdateAccountCommand
        {
            Id = Guid.NewGuid(),
            Name = "Missing",
            AccountTypeId = AccountType.CashId,
            BalanceDate = Today
        }, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_ThenRestore_TogglesVisibility()
    {
        using var db = CreateDb();
        var account = AccountTestData.Account(AccountType.CheckingId, 10m, Today);
        db.Accounts.Add(account);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var list = new GetAccountsQueryHandler(db);

        await new DeleteAccountCommandHandler(db).Handle(new DeleteAccountCommand(account.Id), CancellationToken.None);
        Assert.Empty(await list.Handle(new GetAccountsQuery(), CancellationToken.None));

        await new RestoreAccountCommandHandler(db).Handle(new RestoreAccountCommand(account.Id), CancellationToken.None);
        var restored = Assert.Single(await list.Handle(new GetAccountsQuery(), CancellationToken.None));
        Assert.Equal(AccountType.Checking, restored.AccountTypeCode);
    }

    [Fact]
    public async Task GetAccounts_FlagsCreditCardsAsLiabilities_OrderedByType()
    {
        using var db = CreateDb();
        db.Accounts.AddRange(
            AccountTestData.Account(AccountType.CreditCardId, 300m, Today, name: "Visa"),
            AccountTestData.Account(AccountType.CheckingId, 1000m, Today, name: "Bank"));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await new GetAccountsQueryHandler(db).Handle(new GetAccountsQuery(), CancellationToken.None);

        Assert.Collection(result,
            a => { Assert.Equal("Bank", a.Name); Assert.False(a.IsLiability); },
            a => { Assert.Equal("Visa", a.Name); Assert.True(a.IsLiability); });
    }
}
