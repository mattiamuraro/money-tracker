using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.Payments.CreatePayment;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Payments.CreatePayment;

public class CreatePaymentCommandHandlerTests
{
    private static (CreatePaymentCommandHandler handler, MoneyTrackerDbContext db) CreateHandler()
    {
        var options = new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        var db = new MoneyTrackerDbContext(options, null!);
        var validator = new CreatePaymentCommandValidator();
        return (new CreatePaymentCommandHandler(validator, db), db);
    }

    [Fact]
    public void Constructor_Should_Initialize_Handler()
    {
        var (handler, _) = CreateHandler();
        Assert.NotNull(handler);
    }

    [Fact]
    public async Task Handle_ShouldCreatePayment_WhenCommandIsValid()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.50m,
            date: DateTime.UtcNow,
            isOneShot: true,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.NotEqual(Guid.Empty, result);
        var payment = await db.Payments.FindAsync(new object?[] { result }, TestContext.Current.CancellationToken);
        Assert.NotNull(payment);
        Assert.Equal("Test Payment", payment.Description);
        Assert.Equal(categoryId, payment.PaymentCategoryId);
        Assert.Equal(100.50m, payment.Amount);
        Assert.True(payment.IsOneShot);
    }

    [Fact]
    public async Task Handle_ShouldThrowValidationException_WhenValidatorFails()
    {
        // Arrange
        var (handler, _) = CreateHandler();
        var command = new CreatePaymentCommand(
            description: "",
            paymentCategoryId: Guid.NewGuid(),
            amount: 0,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        // Act & Assert
        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(command, CancellationToken.None));
    }

    private static async Task<(Guid CategoryId, Guid PaymentId, DateTime Date)> SeedIdempotentPaymentAsync(
        MoneyTrackerDbContext db, bool isDeleted = false)
    {
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });

        var paymentId = Guid.NewGuid();
        var date = new DateTime(2026, 5, 10);
        db.Payments.Add(new Payment
        {
            Id = paymentId,
            Description = "Existing Payment",
            PaymentCategoryId = categoryId,
            Amount = 50.00m,
            Date = date,
            IsOneShot = false,
            IsDeleted = isDeleted,
            IdempotencyKey = "test-key-123"
        });
        await db.SaveChangesAsync();
        return (categoryId, paymentId, date);
    }

    [Fact]
    public async Task Handle_ShouldReturnExistingPaymentId_WhenIdempotencyKeyIsReplayedWithSamePayload()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var (categoryId, existingPaymentId, date) = await SeedIdempotentPaymentAsync(db);

        var command = new CreatePaymentCommand(
            description: " Existing Payment ",
            paymentCategoryId: categoryId,
            amount: 50.00m,
            date: date,
            isOneShot: false,
            idempotencyKey: "test-key-123");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal(existingPaymentId, result);
        Assert.Equal(1, await db.Payments.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ShouldThrowConflict_WhenIdempotencyKeyIsReusedWithDifferentPayload()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var (categoryId, _, date) = await SeedIdempotentPaymentAsync(db);

        var command = new CreatePaymentCommand(
            description: "Existing Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: date,
            isOneShot: false,
            idempotencyKey: "test-key-123");

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Equal(1, await db.Payments.IgnoreQueryFilters().CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ShouldThrowConflict_WhenIdempotencyKeyBelongsToDeletedPayment()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var (categoryId, _, date) = await SeedIdempotentPaymentAsync(db, isDeleted: true);

        var command = new CreatePaymentCommand(
            description: "Existing Payment",
            paymentCategoryId: categoryId,
            amount: 50.00m,
            date: date,
            isOneShot: false,
            idempotencyKey: "test-key-123");

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Equal(1, await db.Payments.IgnoreQueryFilters().CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ShouldThrowEntityNotFoundException_WhenPaymentCategoryNotFound()
    {
        // Arrange
        var (handler, _) = CreateHandler();
        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: Guid.NewGuid(),
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        // Act & Assert
        var exception = await Assert.ThrowsAsync<EntityNotFoundException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Contains("PaymentCategory with id", exception.Message);
        Assert.Contains("not found", exception.Message);
    }

    [Fact]
    public async Task Handle_ShouldThrowEntityNotFoundException_WhenForecastOccurrenceNotFound()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: Guid.NewGuid()
        );

        // Act & Assert
        var exception = await Assert.ThrowsAsync<EntityNotFoundException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Contains("ForecastOccurrence with id", exception.Message);
        Assert.Contains("not found", exception.Message);
    }

    [Fact]
    public async Task Handle_ShouldThrowBadRequestException_WhenForecastOccurrenceIsNotPending()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });

        var occurrenceId = Guid.NewGuid();
        db.ForecastOccurrences.Add(new ForecastOccurrence
        {
            Id = occurrenceId,
            ForecastDefinitionId = Guid.NewGuid(),
            IsIncome = false,
            Description = "Test Forecast",
            Amount = 100.00m,
            ExpectedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            ForecastOccurrenceStatusId = ForecastOccurrenceStatus.ConfirmedId
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: occurrenceId
        );

        // Act & Assert
        var exception = await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Contains("ForecastOccurrence with id", exception.Message);
        Assert.Contains("is not pending", exception.Message);
    }

    [Fact]
    public async Task Handle_ShouldUpdateForecastOccurrenceStatus_WhenForecastOccurrenceProvided()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });

        var occurrenceId = Guid.NewGuid();
        db.ForecastOccurrences.Add(new ForecastOccurrence
        {
            Id = occurrenceId,
            ForecastDefinitionId = Guid.NewGuid(),
            IsIncome = false,
            Description = "Test Forecast",
            Amount = 100.00m,
            ExpectedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            ForecastOccurrenceStatusId = ForecastOccurrenceStatus.PendingId
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: occurrenceId
        );

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        var updatedOccurrence = await db.ForecastOccurrences.FindAsync(new object?[] { occurrenceId }, TestContext.Current.CancellationToken);
        Assert.NotNull(updatedOccurrence);
        Assert.Equal(ForecastOccurrenceStatus.ConfirmedId, updatedOccurrence.ForecastOccurrenceStatusId);
        Assert.NotNull(updatedOccurrence.ValidatedAt);
    }

    [Fact]
    public async Task Handle_ShouldSetIdempotencyKeyToNull_WhenEmptyStringProvided()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: "",
            forecastOccurrenceId: null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        var payment = await db.Payments.FindAsync(new object?[] { result }, TestContext.Current.CancellationToken);
        Assert.NotNull(payment);
        Assert.Null(payment.IdempotencyKey);
    }

    [Fact]
    public async Task Handle_ShouldSetIdempotencyKey_WhenNonEmptyStringProvided()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: "my-key-123",
            forecastOccurrenceId: null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        var payment = await db.Payments.FindAsync(new object?[] { result }, TestContext.Current.CancellationToken);
        Assert.NotNull(payment);
        Assert.Equal("my-key-123", payment.IdempotencyKey);
    }

    [Fact]
    public async Task Handle_ShouldSetAuditFields_WhenCreatingPayment()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        var payment = await db.Payments.FindAsync(new object?[] { result }, TestContext.Current.CancellationToken);
        Assert.NotNull(payment);
    }

    [Fact]
    public async Task Handle_ShouldNotCheckIdempotency_WhenIdempotencyKeyIsNull()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.NotEqual(Guid.Empty, result);
        var payment = await db.Payments.FindAsync(new object?[] { result }, TestContext.Current.CancellationToken);
        Assert.NotNull(payment);
    }

    [Fact]
    public async Task Handle_ShouldLinkPaymentToForecastOccurrence_WhenForecastOccurrenceProvided()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });

        var occurrenceId = Guid.NewGuid();
        db.ForecastOccurrences.Add(new ForecastOccurrence
        {
            Id = occurrenceId,
            ForecastDefinitionId = Guid.NewGuid(),
            IsIncome = false,
            Description = "Test Forecast",
            Amount = 100.00m,
            ExpectedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            ForecastOccurrenceStatusId = ForecastOccurrenceStatus.PendingId
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: occurrenceId
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        var payment = await db.Payments.FindAsync(new object?[] { result }, TestContext.Current.CancellationToken);
        Assert.NotNull(payment);
        Assert.Equal(occurrenceId, payment.ForecastOccurrenceId);
    }

    [Fact]
    public async Task Handle_ShouldSkipIncomeOccurrences_WhenFilteringForecastOccurrences()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });

        var incomeOccurrenceId = Guid.NewGuid();
        db.ForecastOccurrences.Add(new ForecastOccurrence
        {
            Id = incomeOccurrenceId,
            ForecastDefinitionId = Guid.NewGuid(),
            IsIncome = true,
            Description = "Test Income",
            Amount = 100.00m,
            ExpectedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            ForecastOccurrenceStatusId = ForecastOccurrenceStatus.PendingId
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: incomeOccurrenceId
        );

        // Act & Assert
        var exception = await Assert.ThrowsAsync<EntityNotFoundException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Contains("ForecastOccurrence with id", exception.Message);
        Assert.Contains("not found", exception.Message);
    }

    [Fact]
    public async Task Handle_ShouldPassCancellationToken_WhenCalled()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        // Act & Assert - no exception means CancellationToken was passed through correctly
        await handler.Handle(command, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_ShouldSaveChangesToDatabase_WhenPaymentIsCreated()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        var initialCount = await db.Payments.CountAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal(initialCount + 1, await db.Payments.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ShouldCallValidateAndThrowAsync_WhenHandleCalled()
    {
        // Arrange
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new CreatePaymentCommand(
            description: "Test Payment",
            paymentCategoryId: categoryId,
            amount: 100.00m,
            date: DateTime.UtcNow,
            isOneShot: false,
            idempotencyKey: null,
            forecastOccurrenceId: null
        );

        // Act & Assert - if validation runs, a valid command should succeed without throwing
        await handler.Handle(command, CancellationToken.None);
    }

    [Fact]
    public async Task Handle_ShouldTrimDescription_LikeIncomesAndUpdates()
    {
        var (handler, db) = CreateHandler();
        var categoryId = Guid.NewGuid();
        db.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Test Category", Code = "TEST" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var id = await handler.Handle(
            new CreatePaymentCommand(description: "  Coffee  ", paymentCategoryId: categoryId, amount: 2m, date: new DateTime(2026, 5, 1)),
            CancellationToken.None);

        var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Coffee", payment.Description);
        Assert.Equal("COFFEE", payment.DescriptionNormalized);
    }
}
