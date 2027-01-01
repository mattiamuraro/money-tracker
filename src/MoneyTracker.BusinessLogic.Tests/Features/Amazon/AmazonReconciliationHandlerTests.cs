using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Amazon.ApplyAmazonReconciliation;
using MoneyTracker.BusinessLogic.Features.Amazon.GetAmazonReconciliation;
using MoneyTracker.BusinessLogic.Features.Amazon.ImportAmazonCharges;
using MoneyTracker.BusinessLogic.Features.Amazon.UndoAmazonReconciliation;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Amazon;

public class AmazonReconciliationHandlerTests
{
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));

    private static PaymentCategory Category(MoneyTrackerDbContext db, string name)
    {
        var category = new PaymentCategory { Id = Guid.CreateVersion7(), Name = name, Code = name[..3].ToUpperInvariant() };
        db.PaymentCategories.Add(category);
        db.SaveChanges();
        return category;
    }

    private static Payment Payment(MoneyTrackerDbContext db, string description, decimal amount, DateTime date, Guid categoryId)
    {
        var payment = new Payment { Id = Guid.CreateVersion7(), Description = description, Amount = amount, Date = date, PaymentCategoryId = categoryId };
        db.Payments.Add(payment);
        db.SaveChanges();
        return payment;
    }

    private static AmazonChargeInput ChargeInput(string order, int day, decimal amount) =>
        new() { OrderNumber = order, Date = new DateOnly(2026, 12, day), Amount = amount, PaymentMethod = "Visa ****1234" };

    private static AmazonOrderInput OrderInput(string order, params string[] titles) =>
        new() { OrderNumber = order, Items = titles.Select(t => new AmazonOrderItemInput { Title = t }).ToList() };

    private static Task<ImportAmazonChargesResult> Import(MoneyTrackerDbContext db, List<AmazonChargeInput> charges, params AmazonOrderInput[] orders) =>
        new ImportAmazonChargesCommandHandler(new ImportAmazonChargesCommandValidator(), db)
            .Handle(new ImportAmazonChargesCommand { Charges = charges, Orders = [.. orders] }, CancellationToken.None);

    private static Task<AmazonReconciliationDto> Get(MoneyTrackerDbContext db) =>
        new GetAmazonReconciliationQueryHandler(db).Handle(new GetAmazonReconciliationQuery(), CancellationToken.None);

    private static Task<ApplyAmazonReconciliationResult> Apply(MoneyTrackerDbContext db, ApplyAmazonReconciliationCommand command) =>
        new ApplyAmazonReconciliationCommandHandler(new ApplyAmazonReconciliationCommandValidator(), db, Time)
            .Handle(command, CancellationToken.None);

    private static Task Undo(MoneyTrackerDbContext db, AmazonReconciliationUndo undo) =>
        new UndoAmazonReconciliationCommandHandler(db).Handle(new UndoAmazonReconciliationCommand { Undo = undo }, CancellationToken.None);

    [Fact]
    public async Task Import_StoresChargesAndProducts_AndSkipsRefunds()
    {
        using var db = InMemoryDbContextFactory.Create();

        var result = await Import(db,
            [ChargeInput("402-1111111-1111111", 3, 23.40m), ChargeInput("402-1111111-1111111", 5, -5m)],
            OrderInput("402-1111111-1111111", "Cavo USB-C", "Mouse"));

        Assert.Equal(1, result.Imported);
        Assert.Equal(0, result.AlreadyPresent);
        Assert.Equal(1, result.RefundsSkipped);
        Assert.Equal(1, result.Pending);
        var order = await db.AmazonOrders.Include(o => o.Items).SingleAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["Cavo USB-C", "Mouse"], order.Items.Select(i => i.Title).Order().ToArray());
    }

    [Fact]
    public async Task Import_Again_WithOverlap_AddsOnlyNewCharges_AndKeepsIdenticalChargesApart()
    {
        using var db = InMemoryDbContextFactory.Create();
        await Import(db, [ChargeInput("402-1111111-1111111", 3, 10m), ChargeInput("402-1111111-1111111", 3, 10m)]);

        var result = await Import(db,
            [ChargeInput("402-1111111-1111111", 3, 10m), ChargeInput("402-1111111-1111111", 3, 10m), ChargeInput("402-2222222-2222222", 4, 7m)]);

        Assert.Equal(1, result.Imported);
        Assert.Equal(2, result.AlreadyPresent);
        Assert.Equal(3, await db.AmazonCharges.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal([1, 2], db.AmazonCharges.Where(c => c.Amount == 10m).Select(c => c.Sequence).Order().ToArray());
    }

    [Fact]
    public async Task Import_ReplacesProducts_OnlyWhenTheExportListsAny()
    {
        using var db = InMemoryDbContextFactory.Create();
        await Import(db, [ChargeInput("402-1111111-1111111", 3, 10m)], OrderInput("402-1111111-1111111", "Old"));

        await Import(db, [ChargeInput("402-1111111-1111111", 3, 10m)], OrderInput("402-1111111-1111111"));
        Assert.Equal(["Old"], db.AmazonOrderItems.Select(i => i.Title).ToArray());

        await Import(db, [ChargeInput("402-1111111-1111111", 3, 10m)], OrderInput("402-1111111-1111111", "New"));
        Assert.Equal(["New"], db.AmazonOrderItems.Select(i => i.Title).ToArray());
    }

    [Fact]
    public async Task Import_InvalidOrderNumber_IsRejected()
    {
        using var db = InMemoryDbContextFactory.Create();

        await Assert.ThrowsAsync<ValidationException>(() => Import(db, [ChargeInput("<script>", 3, 10m)]));
    }

    [Fact]
    public async Task Get_ProposesPairs_AndShowsUnmatchedOnBothSides()
    {
        using var db = InMemoryDbContextFactory.Create();
        var generic = Category(db, "Generic");
        var matched = Payment(db, "AMAZON MKTPLACE", 23.40m, new DateTime(2026, 12, 5), generic.Id);
        var noCharge = Payment(db, "Amzn Digital", 4.99m, new DateTime(2026, 12, 6), generic.Id);
        Payment(db, "Supermarket", 23.40m, new DateTime(2026, 12, 5), generic.Id);
        Payment(db, "Amazon too old", 23.40m, new DateTime(2026, 10, 1), generic.Id);
        await Import(db, [ChargeInput("402-1111111-1111111", 3, 23.40m), ChargeInput("402-2222222-2222222", 4, 99m)]);

        var result = await Get(db);

        Assert.Equal(2, result.Charges.Count);
        Assert.Equal([matched.Id, noCharge.Id], result.Payments.Select(p => p.Id).ToArray());
        var match = Assert.Single(result.Matches);
        Assert.Equal(matched.Id, match.PaymentId);
        Assert.Equal(result.Charges.Single(c => c.Amount == 23.40m).Id, match.ChargeId);
    }

    [Fact]
    public async Task Get_WithoutPendingCharges_IsEmpty()
    {
        using var db = InMemoryDbContextFactory.Create();
        var generic = Category(db, "Generic");
        Payment(db, "AMAZON", 10m, new DateTime(2026, 12, 5), generic.Id);

        var result = await Get(db);

        Assert.Empty(result.Charges);
        Assert.Empty(result.Payments);
    }

    [Fact]
    public async Task Apply_LinksSetsCategoryAndDescription_AndIgnores()
    {
        using var db = InMemoryDbContextFactory.Create();
        var generic = Category(db, "Generic");
        var tech = Category(db, "Tech");
        var payment = Payment(db, "AMAZON", 23.40m, new DateTime(2026, 12, 5), generic.Id);
        var other = Payment(db, "AMAZON PRIME", 4.99m, new DateTime(2026, 12, 6), generic.Id);
        await Import(db,
            [ChargeInput("402-1111111-1111111", 3, 23.40m), ChargeInput("402-2222222-2222222", 4, 15m)],
            OrderInput("402-1111111-1111111", "Cavo USB-C"));
        var charges = (await Get(db)).Charges;
        var linkedCharge = charges.Single(c => c.Amount == 23.40m);
        var giftCardCharge = charges.Single(c => c.Amount == 15m);

        var result = await Apply(db, new ApplyAmazonReconciliationCommand
        {
            Assignments =
            [
                new() { PaymentId = payment.Id, ChargeId = linkedCharge.Id, CategoryId = tech.Id },
                new() { PaymentId = other.Id, CategoryId = tech.Id },
            ],
            IgnoredChargeIds = [giftCardCharge.Id],
            UpdateDescriptions = true,
        });

        Assert.Equal(1, result.Linked);
        Assert.Equal(2, result.CategoriesChanged);
        Assert.Equal(1, result.Ignored);
        var saved = await db.Payments.SingleAsync(p => p.Id == payment.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Amazon - Cavo USB-C", saved.Description);
        Assert.Equal(tech.Id, saved.PaymentCategoryId);
        Assert.Equal("AMAZON PRIME", (await db.Payments.SingleAsync(p => p.Id == other.Id, cancellationToken: TestContext.Current.CancellationToken)).Description);
        Assert.Equal(payment.Id, (await db.AmazonCharges.SingleAsync(c => c.Id == linkedCharge.Id, cancellationToken: TestContext.Current.CancellationToken)).PaymentId);
        Assert.Empty((await Get(db)).Charges);
    }

    [Fact]
    public async Task Apply_ChargeAlreadyReconciled_IsAConflict()
    {
        using var db = InMemoryDbContextFactory.Create();
        var generic = Category(db, "Generic");
        var first = Payment(db, "AMAZON", 10m, new DateTime(2026, 12, 5), generic.Id);
        var second = Payment(db, "AMAZON", 10m, new DateTime(2026, 12, 6), generic.Id);
        await Import(db, [ChargeInput("402-1111111-1111111", 3, 10m)]);
        var chargeId = (await Get(db)).Charges.Single().Id;
        await Apply(db, new ApplyAmazonReconciliationCommand { Assignments = [new() { PaymentId = first.Id, ChargeId = chargeId }] });

        await Assert.ThrowsAsync<ConflictException>(() =>
            Apply(db, new ApplyAmazonReconciliationCommand { Assignments = [new() { PaymentId = second.Id, ChargeId = chargeId }] }));
        await Assert.ThrowsAsync<ConflictException>(() =>
            Apply(db, new ApplyAmazonReconciliationCommand { Assignments = [new() { PaymentId = first.Id }] }));
    }

    [Fact]
    public async Task Apply_SameChargeTwice_IsRejected()
    {
        using var db = InMemoryDbContextFactory.Create();
        var chargeId = Guid.CreateVersion7();

        await Assert.ThrowsAsync<ValidationException>(() => Apply(db, new ApplyAmazonReconciliationCommand
        {
            Assignments = [new() { PaymentId = Guid.CreateVersion7(), ChargeId = chargeId }],
            IgnoredChargeIds = [chargeId],
        }));
    }

    [Fact]
    public async Task DeletingTheLinkedPayment_MakesTheChargePendingAgain()
    {
        using var db = InMemoryDbContextFactory.Create();
        var generic = Category(db, "Generic");
        var payment = Payment(db, "AMAZON", 10m, new DateTime(2026, 12, 5), generic.Id);
        await Import(db, [ChargeInput("402-1111111-1111111", 3, 10m)]);
        var chargeId = (await Get(db)).Charges.Single().Id;
        await Apply(db, new ApplyAmazonReconciliationCommand { Assignments = [new() { PaymentId = payment.Id, ChargeId = chargeId }] });

        payment.IsDeleted = true;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(chargeId, Assert.Single((await Get(db)).Charges).Id);
    }

    [Fact]
    public async Task Get_SuggestsTheCategoryChosenForTheSameProductBefore()
    {
        using var db = InMemoryDbContextFactory.Create();
        var generic = Category(db, "Generic");
        var tech = Category(db, "Tech");
        var old = Payment(db, "AMAZON", 10m, new DateTime(2026, 12, 1), generic.Id);
        await Import(db, [ChargeInput("402-1111111-1111111", 1, 10m)], OrderInput("402-1111111-1111111", "Cavo USB-C 2m"));
        var oldCharge = (await Get(db)).Charges.Single().Id;
        await Apply(db, new ApplyAmazonReconciliationCommand { Assignments = [new() { PaymentId = old.Id, ChargeId = oldCharge, CategoryId = tech.Id }] });

        await Import(db, [ChargeInput("402-2222222-2222222", 15, 12m)], OrderInput("402-2222222-2222222", "Cavo USB-C 2m"));

        Assert.Equal(tech.Id, Assert.Single((await Get(db)).Charges).SuggestedCategoryId);
    }

    [Fact]
    public async Task Undo_RestoresPaymentsAndCharges()
    {
        using var db = InMemoryDbContextFactory.Create();
        var generic = Category(db, "Generic");
        var tech = Category(db, "Tech");
        var payment = Payment(db, "AMAZON", 23.40m, new DateTime(2026, 12, 5), generic.Id);
        await Import(db,
            [ChargeInput("402-1111111-1111111", 3, 23.40m), ChargeInput("402-2222222-2222222", 4, 15m)],
            OrderInput("402-1111111-1111111", "Cavo USB-C"));
        var charges = (await Get(db)).Charges;
        var result = await Apply(db, new ApplyAmazonReconciliationCommand
        {
            Assignments = [new() { PaymentId = payment.Id, ChargeId = charges[0].Id, CategoryId = tech.Id }],
            IgnoredChargeIds = [charges[1].Id],
            UpdateDescriptions = true,
        });

        await Undo(db, result.Undo);

        var restored = await db.Payments.SingleAsync(p => p.Id == payment.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("AMAZON", restored.Description);
        Assert.Equal(generic.Id, restored.PaymentCategoryId);
        var state = await Get(db);
        Assert.Equal(2, state.Charges.Count);
        Assert.Single(state.Matches);
    }
}
