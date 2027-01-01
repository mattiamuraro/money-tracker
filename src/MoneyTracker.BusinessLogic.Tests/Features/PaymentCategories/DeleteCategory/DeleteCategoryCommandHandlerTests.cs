using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Exceptions;
using MoneyTracker.BusinessLogic.Features.PaymentCategories.DeleteCategory;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.PaymentCategories.DeleteCategory;

public class DeleteCategoryCommandHandlerTests
{
    private readonly MoneyTrackerDbContext _dbContext;

    public DeleteCategoryCommandHandlerTests()
    {
        // Use in-memory database for testing
        var options = new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _dbContext = new MoneyTrackerDbContext(options, null!);
    }

    [Fact]
    public void Constructor_Should_Initialize_Handler()
    {
        // Act
        var handler = new DeleteCategoryCommandHandler(_dbContext);

        // Assert
        Assert.NotNull(handler);
    }

    [Fact]
    public async Task Handle_ShouldDeleteCategory_WhenCategoryExistsAndHasNoPayments()
    {
        // Arrange
        var categoryId = Guid.NewGuid();
        var category = new PaymentCategory
        {
            Id = categoryId,
            Name = "Test Category",
            Code = "TST"
        };
        _dbContext.PaymentCategories.Add(category);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new DeleteCategoryCommand(categoryId);
        var handler = new DeleteCategoryCommandHandler(_dbContext);

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        var deletedCategory = await _dbContext.PaymentCategories.FindAsync(new object?[] { categoryId }, TestContext.Current.CancellationToken);
        Assert.Null(deletedCategory);
    }

    [Fact]
    public async Task Handle_ShouldThrowEntityNotFoundException_WhenCategoryDoesNotExist()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var command = new DeleteCategoryCommand(nonExistentId);
        var handler = new DeleteCategoryCommandHandler(_dbContext);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<EntityNotFoundException>(
            () => handler.Handle(command, CancellationToken.None));
        Assert.Equal($"Payment category with id {nonExistentId} not found", exception.Message);
    }

    [Fact]
    public async Task Handle_ShouldThrowConflictException_WhenCategoryHasAssociatedPayments()
    {
        // Arrange
        var categoryId = Guid.NewGuid();
        var category = new PaymentCategory
        {
            Id = categoryId,
            Name = "Test Category",
            Code = "TST"
        };
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            Description = "Test Payment",
            PaymentCategoryId = categoryId,
            Amount = 100.00m,
            Date = DateTime.UtcNow,
            PaymentCategory = category
        };
        category.Payments.Add(payment);

        _dbContext.PaymentCategories.Add(category);
        _dbContext.Payments.Add(payment);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new DeleteCategoryCommand(categoryId);
        var handler = new DeleteCategoryCommandHandler(_dbContext);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(command, CancellationToken.None));
        Assert.Equal("Cannot delete a category that has associated payments (including deleted ones).", exception.Message);
    }

    [Fact]
    public async Task Handle_ShouldRespectCancellationToken()
    {
        // Arrange
        var categoryId = Guid.NewGuid();
        var category = new PaymentCategory
        {
            Id = categoryId,
            Name = "Test Category",
            Code = "TST"
        };
        _dbContext.PaymentCategories.Add(category);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var command = new DeleteCategoryCommand(categoryId);
        var handler = new DeleteCategoryCommandHandler(_dbContext);
        var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => handler.Handle(command, cts.Token));
    }

    [Fact]
    public async Task Handle_ShouldThrowConflictException_WhenCategoryHasOnlySoftDeletedPayments()
    {
        var categoryId = Guid.NewGuid();
        _dbContext.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Old", Code = "OLD" });
        _dbContext.Payments.Add(new Payment
        {
            Id = Guid.NewGuid(),
            Description = "Deleted payment",
            PaymentCategoryId = categoryId,
            Amount = 10m,
            Date = DateTime.UtcNow,
            IsDeleted = true
        });
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var handler = new DeleteCategoryCommandHandler(_dbContext);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new DeleteCategoryCommand(categoryId), CancellationToken.None));
        Assert.True(await _dbContext.PaymentCategories.AnyAsync(c => c.Id == categoryId, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ShouldThrowConflictException_WhenCategoryIsUsedByForecastExpense()
    {
        var categoryId = Guid.NewGuid();
        var ruleId = Guid.NewGuid();
        _dbContext.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Rent", Code = "RNT" });
        _dbContext.ForecastRecurrenceRuleTypes.Add(new ForecastRecurrenceRuleType { Id = ruleId, Name = "Month", Code = ForecastRecurrenceRuleType.Month });
        _dbContext.ForecastExpenses.Add(new ForecastExpense
        {
            Id = Guid.NewGuid(),
            Description = "Rent",
            Amount = 800m,
            RecurrenceStart = new DateOnly(2026, 1, 1),
            Interval = 1,
            ForecastRecurrenceRuleTypeId = ruleId,
            PaymentCategoryId = categoryId,
            IsActive = false
        });
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var handler = new DeleteCategoryCommandHandler(_dbContext);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new DeleteCategoryCommand(categoryId), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_ShouldThrowConflictException_WhenCategoryIsUsedByForecastOccurrence()
    {
        var categoryId = Guid.NewGuid();
        _dbContext.PaymentCategories.Add(new PaymentCategory { Id = categoryId, Name = "Rent", Code = "RNT" });
        _dbContext.ForecastOccurrences.Add(new ForecastOccurrence
        {
            Id = Guid.NewGuid(),
            ForecastDefinitionId = Guid.NewGuid(),
            Description = "Rent",
            Amount = 800m,
            ExpectedDate = new DateOnly(2026, 1, 1),
            PaymentCategoryId = categoryId
        });
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var handler = new DeleteCategoryCommandHandler(_dbContext);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new DeleteCategoryCommand(categoryId), CancellationToken.None));
    }
}
