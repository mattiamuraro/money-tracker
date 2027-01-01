using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Receivables.CloseReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.CreateReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.DeleteReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.GetReceivables;
using MoneyTracker.BusinessLogic.Features.Receivables.ReopenReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.RestoreReceivable;
using MoneyTracker.BusinessLogic.Features.Receivables.UpdateReceivable;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Receivables;

public class ReceivableHandlerTests
{
    private static readonly DateOnly Start = new(2026, 11, 1);

    private static Task<Guid> Create(MoneyTrackerDbContext db, CreateReceivableCommand command) =>
        new CreateReceivableCommandHandler(new CreateReceivableCommandValidator(), db).Handle(command, CancellationToken.None);

    private static CreateReceivableCommand Valid() => new()
    {
        Description = "  Concert tickets  ",
        Counterparty = "  Marco  ",
        Amount = 120m,
        StartDate = Start,
        ExpectedCloseDate = Start.AddMonths(1)
    };

    private static List<ReceivableDto> List(MoneyTrackerDbContext db) =>
        new GetReceivablesQueryHandler(db).Handle(new GetReceivablesQuery(), CancellationToken.None).GetAwaiter().GetResult();

    [Fact]
    public async Task Create_PersistsTrimmedReceivable()
    {
        using var db = InMemoryDbContextFactory.Create();

        var id = await Create(db, Valid());

        var receivable = await db.Receivables.SingleAsync(r => r.Id == id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Concert tickets", receivable.Description);
        Assert.Equal("Marco", receivable.Counterparty);
        Assert.Equal(120m, receivable.Amount);
        Assert.Equal(Start, receivable.StartDate);
        Assert.Equal(Start.AddMonths(1), receivable.ExpectedCloseDate);
        Assert.Null(receivable.ClosedDate);
    }

    [Fact]
    public async Task Create_AllowsUnknownCloseDate()
    {
        using var db = InMemoryDbContextFactory.Create();
        var command = Valid();
        command.ExpectedCloseDate = null;

        var id = await Create(db, command);

        Assert.Null((await db.Receivables.SingleAsync(r => r.Id == id, cancellationToken: TestContext.Current.CancellationToken)).ExpectedCloseDate);
    }

    [Theory]
    [InlineData("", "Marco", 10, 0)]
    [InlineData("Loan", " ", 10, 0)]
    [InlineData("Loan", "Marco", 0, 0)]
    [InlineData("Loan", "Marco", 10, -1)]
    public async Task Create_InvalidInput_IsRejected(string description, string counterparty, decimal amount, int closeOffsetDays)
    {
        using var db = InMemoryDbContextFactory.Create();

        await Assert.ThrowsAsync<ValidationException>(() => Create(db, new CreateReceivableCommand
        {
            Description = description,
            Counterparty = counterparty,
            Amount = amount,
            StartDate = Start,
            ExpectedCloseDate = Start.AddDays(closeOffsetDays)
        }));
    }

    [Fact]
    public async Task Update_ChangesFields_AndMissingReceivableThrows()
    {
        using var db = InMemoryDbContextFactory.Create();
        var id = await Create(db, Valid());
        var handler = new UpdateReceivableCommandHandler(new UpdateReceivableCommandValidator(), db);

        await handler.Handle(new UpdateReceivableCommand
        {
            Id = id,
            Description = "Deposit",
            Counterparty = "Landlord",
            Amount = 800m,
            StartDate = Start,
            ExpectedCloseDate = null
        }, CancellationToken.None);

        var updated = await db.Receivables.SingleAsync(r => r.Id == id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Deposit", updated.Description);
        Assert.Equal("Landlord", updated.Counterparty);
        Assert.Equal(800m, updated.Amount);
        Assert.Null(updated.ExpectedCloseDate);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => handler.Handle(new UpdateReceivableCommand
        {
            Id = Guid.NewGuid(),
            Description = "x",
            Counterparty = "y",
            Amount = 1m,
            StartDate = Start
        }, CancellationToken.None));
    }

    [Fact]
    public async Task Close_ThenReopen_TogglesClosedDate()
    {
        using var db = InMemoryDbContextFactory.Create();
        var id = await Create(db, Valid());

        await new CloseReceivableCommandHandler(db).Handle(
            new CloseReceivableCommand { ReceivableId = id, ClosedDate = Start.AddDays(10) }, CancellationToken.None);
        Assert.Equal(Start.AddDays(10), (await db.Receivables.SingleAsync(r => r.Id == id, cancellationToken: TestContext.Current.CancellationToken)).ClosedDate);

        await new ReopenReceivableCommandHandler(db).Handle(new ReopenReceivableCommand(id), CancellationToken.None);
        Assert.Null((await db.Receivables.SingleAsync(r => r.Id == id, cancellationToken: TestContext.Current.CancellationToken)).ClosedDate);
    }

    [Fact]
    public async Task Close_BeforeStartDate_IsRejected()
    {
        using var db = InMemoryDbContextFactory.Create();
        var id = await Create(db, Valid());

        await Assert.ThrowsAsync<BadRequestException>(() => new CloseReceivableCommandHandler(db).Handle(
            new CloseReceivableCommand { ReceivableId = id, ClosedDate = Start.AddDays(-1) }, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_ThenRestore_TogglesVisibility()
    {
        using var db = InMemoryDbContextFactory.Create();
        var id = await Create(db, Valid());

        await new DeleteReceivableCommandHandler(db).Handle(new DeleteReceivableCommand(id), CancellationToken.None);
        Assert.Empty(List(db));

        await new RestoreReceivableCommandHandler(db).Handle(new RestoreReceivableCommand(id), CancellationToken.None);
        Assert.Single(List(db));
    }

    [Fact]
    public async Task GetReceivables_ListsOpenByExpectedDate_ThenClosedMostRecentFirst()
    {
        using var db = InMemoryDbContextFactory.Create();
        Receivable Item(string description, DateOnly? expected, DateOnly? closed = null) => new()
        {
            Id = Guid.CreateVersion7(),
            Description = description,
            Counterparty = "Someone",
            Amount = 10m,
            StartDate = Start,
            ExpectedCloseDate = expected,
            ClosedDate = closed
        };
        db.Receivables.AddRange(
            Item("closed-old", null, Start.AddDays(1)),
            Item("open-unknown", null),
            Item("open-late", Start.AddDays(40)),
            Item("closed-new", null, Start.AddDays(5)),
            Item("open-soon", Start.AddDays(5)));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            ["open-soon", "open-late", "open-unknown", "closed-new", "closed-old"],
            List(db).Select(r => r.Description));
    }
}
