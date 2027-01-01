using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Payments.RestorePayment;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Payments.RestorePayment;

public class RestorePaymentCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options, null);

    private static RestorePaymentCommandHandler CreateHandler(MoneyTrackerDbContext db) =>
        new(db, new FakeTimeProvider(Now));

    private static Payment NewPayment(Guid? occurrenceId = null, bool isDeleted = true) => new()
    {
        Id = Guid.NewGuid(),
        Description = "Electricity",
        Amount = 80m,
        Date = new DateTime(2026, 12, 10),
        ForecastOccurrenceId = occurrenceId,
        IsDeleted = isDeleted,
        DeletedAt = isDeleted ? new DateTime(2026, 12, 27) : null,
        DeletedBy = isDeleted ? Guid.NewGuid() : null
    };

    private static ForecastOccurrence NewOccurrence(Guid statusId) => new()
    {
        Id = Guid.NewGuid(),
        Description = "Electricity",
        Amount = 80m,
        ExpectedDate = new DateOnly(2026, 12, 9),
        ForecastOccurrenceStatusId = statusId,
        IsIncome = false,
        ForecastDefinitionId = Guid.NewGuid()
    };

    private static Task<Payment> Reload(MoneyTrackerDbContext db, Guid id) =>
        db.Payments.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id);

    [Fact]
    public async Task Handle_Should_ThrowNotFound_When_PaymentDoesNotExist()
    {
        using var db = CreateDbContext();

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => CreateHandler(db).Handle(new RestorePaymentCommand(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_Should_Restore_And_ClearDeletionAudit_When_PaymentIsDeleted()
    {
        using var db = CreateDbContext();
        var payment = NewPayment();
        db.Payments.Add(payment);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestorePaymentCommand(payment.Id), CancellationToken.None);

        var restored = await Reload(db, payment.Id);
        Assert.False(restored.IsDeleted);
        Assert.Null(restored.DeletedAt);
        Assert.Null(restored.DeletedBy);
    }

    [Fact]
    public async Task Handle_Should_DoNothing_When_PaymentIsNotDeleted()
    {
        using var db = CreateDbContext();
        var payment = NewPayment(isDeleted: false);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestorePaymentCommand(payment.Id), CancellationToken.None);

        Assert.False((await Reload(db, payment.Id)).IsDeleted);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000101")] // pending (delete with Reopen)
    [InlineData("00000000-0000-0000-0000-000000000103")] // skipped (delete with Skip)
    public async Task Handle_Should_ConfirmLinkedOccurrenceAgain(string statusId)
    {
        using var db = CreateDbContext();
        var occurrence = NewOccurrence(Guid.Parse(statusId));
        var payment = NewPayment(occurrence.Id);
        db.ForecastOccurrences.Add(occurrence);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestorePaymentCommand(payment.Id), CancellationToken.None);

        var reloaded = await db.ForecastOccurrences.AsNoTracking().SingleAsync(x => x.Id == occurrence.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ForecastOccurrenceStatus.ConfirmedId, reloaded.ForecastOccurrenceStatusId);
        Assert.Equal(Now.UtcDateTime, reloaded.ValidatedAt);
        Assert.False((await Reload(db, payment.Id)).IsDeleted);
    }

    [Fact]
    public async Task Handle_Should_Conflict_When_OccurrenceWasRecordedByAnotherPayment()
    {
        using var db = CreateDbContext();
        var occurrence = NewOccurrence(ForecastOccurrenceStatus.ConfirmedId);
        var deleted = NewPayment(occurrence.Id);
        var replacement = NewPayment(occurrence.Id, isDeleted: false);
        db.ForecastOccurrences.Add(occurrence);
        db.Payments.AddRange(deleted, replacement);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ConflictException>(
            () => CreateHandler(db).Handle(new RestorePaymentCommand(deleted.Id), CancellationToken.None));

        Assert.True((await Reload(db, deleted.Id)).IsDeleted);
    }

    [Fact]
    public async Task Handle_Should_IgnoreOtherDeletedPayments_When_CheckingTheOccurrence()
    {
        using var db = CreateDbContext();
        var occurrence = NewOccurrence(ForecastOccurrenceStatus.PendingId);
        var target = NewPayment(occurrence.Id);
        var otherDeleted = NewPayment(occurrence.Id);
        db.ForecastOccurrences.Add(occurrence);
        db.Payments.AddRange(target, otherDeleted);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestorePaymentCommand(target.Id), CancellationToken.None);

        Assert.False((await Reload(db, target.Id)).IsDeleted);
    }

    [Fact]
    public async Task Handle_Should_Restore_When_LinkedOccurrenceNoLongerExists()
    {
        using var db = CreateDbContext();
        var payment = NewPayment(Guid.NewGuid());
        db.Payments.Add(payment);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db).Handle(new RestorePaymentCommand(payment.Id), CancellationToken.None);

        Assert.False((await Reload(db, payment.Id)).IsDeleted);
    }
}
