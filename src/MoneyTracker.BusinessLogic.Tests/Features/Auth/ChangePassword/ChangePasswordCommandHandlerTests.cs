using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MoneyTracker.BusinessLogic.Features.Auth.ChangePassword;
using MoneyTracker.BusinessLogic.Features.Auth.Options;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Tests.Features.Auth.ChangePassword;

public class ChangePasswordCommandHandlerTests
{
    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options, null);

    private static PasswordPolicyOptions CreatePolicyOptions() => new()
    {
        MinimumLength = 12,
        MaximumLength = 128,
        PasswordHistoryCount = 3,
        BlockedPasswords = ["password123"]
    };

    private static ChangePasswordCommandHandler CreateHandler(MoneyTrackerDbContext db)
    {
        var passwordHasher = new PasswordHasher<User>();
        var options = Options.Create(CreatePolicyOptions());
        return new ChangePasswordCommandHandler(new ChangePasswordCommandValidator(options), passwordHasher, options, db);
    }

    [Fact]
    public async Task Handle_WithValidRequest_UpdatesPasswordAndHistory()
    {
        using var db = CreateDbContext();
        var passwordHasher = new PasswordHasher<User>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "user1"
        };
        user.PasswordHash = passwordHasher.HashPassword(user, "Current#Password1");

        db.Users.Add(user);
        db.UserPasswordHistories.Add(new UserPasswordHistory
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PasswordHash = user.PasswordHash,
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var oldHash = user.PasswordHash;
        var handler = CreateHandler(db);

        var result = await handler.Handle(new ChangePasswordCommand
        {
            UserId = user.Id,
            CurrentPassword = "Current#Password1",
            NewPassword = "New#Password123"
        }, CancellationToken.None);

        Assert.True(result);

        var savedUser = await db.Users.SingleAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotEqual(oldHash, savedUser.PasswordHash);
        Assert.Equal(2, await db.UserPasswordHistories.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_WithWrongCurrentPassword_ThrowsUnauthorizedAccessException()
    {
        using var db = CreateDbContext();
        var passwordHasher = new PasswordHasher<User>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "user1"
        };
        user.PasswordHash = passwordHasher.HashPassword(user, "Current#Password1");

        db.Users.Add(user);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var handler = CreateHandler(db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.Handle(new ChangePasswordCommand
            {
                UserId = user.Id,
                CurrentPassword = "wrong-password",
                NewPassword = "New#Password123"
            }, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WithRecentPasswordReuse_ThrowsValidationException()
    {
        using var db = CreateDbContext();
        var passwordHasher = new PasswordHasher<User>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "user1"
        };

        var currentHash = passwordHasher.HashPassword(user, "Current#Password1");
        var reusedHash = passwordHasher.HashPassword(user, "Reused#Password1");
        user.PasswordHash = currentHash;

        db.Users.Add(user);
        db.UserPasswordHistories.Add(new UserPasswordHistory
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PasswordHash = currentHash,
            CreatedAt = DateTime.UtcNow.AddDays(-2)
        });
        db.UserPasswordHistories.Add(new UserPasswordHistory
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PasswordHash = reusedHash,
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        });

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var handler = CreateHandler(db);

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.Handle(new ChangePasswordCommand
            {
                UserId = user.Id,
                CurrentPassword = "Current#Password1",
                NewPassword = "Reused#Password1"
            }, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WithValidRequest_RevokesAllActiveRefreshTokens()
    {
        using var db = CreateDbContext();
        var passwordHasher = new PasswordHasher<User>();
        var user = new User { Id = Guid.NewGuid(), Username = "user1" };
        user.PasswordHash = passwordHasher.HashPassword(user, "Current#Password1");
        db.Users.Add(user);
        db.UserRefreshTokens.AddRange(
            new UserRefreshToken { Id = Guid.NewGuid(), UserId = user.Id, TokenHash = "A", CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) },
            new UserRefreshToken { Id = Guid.NewGuid(), UserId = user.Id, TokenHash = "B", CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateHandler(db).Handle(new ChangePasswordCommand
        {
            UserId = user.Id,
            CurrentPassword = "Current#Password1",
            NewPassword = "Brand#New#Password2"
        }, CancellationToken.None);

        Assert.True(result);
        Assert.False(await db.UserRefreshTokens.AnyAsync(x => x.UserId == user.Id && x.RevokedAt == null, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_WithValidRequest_RotatesSecurityStamp()
    {
        using var db = CreateDbContext();
        var passwordHasher = new PasswordHasher<User>();
        var user = new User { Id = Guid.NewGuid(), Username = "user2" };
        user.PasswordHash = passwordHasher.HashPassword(user, "Current#Password1");
        db.Users.Add(user);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var stampBefore = user.SecurityStamp;

        await CreateHandler(db).Handle(new ChangePasswordCommand
        {
            UserId = user.Id,
            CurrentPassword = "Current#Password1",
            NewPassword = "Brand#New#Password2"
        }, CancellationToken.None);

        var reloaded = await db.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotEqual(stampBefore, reloaded.SecurityStamp);
    }
}
