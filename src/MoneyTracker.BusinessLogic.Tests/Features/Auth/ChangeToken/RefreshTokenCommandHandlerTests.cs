using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using MoneyTracker.BusinessLogic.Features.Auth.ChangeToken;
using MoneyTracker.BusinessLogic.Features.Auth.Options;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using System.Security.Cryptography;
using System.Text;
namespace MoneyTracker.BusinessLogic.Tests.Features.Auth.ChangeToken;

public class RefreshTokenCommandHandlerTests
{
    private static readonly JwtOptions DefaultJwtOptions = new()
    {
        Key = "test-key-with-at-least-32-characters-long",
        Issuer = "test-issuer",
        Audience = "test-audience"
    };

    private static string ComputeTokenHash(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options, null);

    private static RefreshTokenCommandHandler CreateHandler(MoneyTrackerDbContext db, TimeProvider? timeProvider = null) =>
        new(new RefreshTokenCommandValidator(),
            Options.Create(DefaultJwtOptions),
            Options.Create(new RefreshTokenOptions { ExpiryDays = 14 }),
            timeProvider ?? TimeProvider.System,
            db);

    [Fact]
    public async Task Handle_WithValidRefreshToken_RotatesToken()
    {
        using var db = CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "user1",
            PasswordHash = "hash"
        };

        var refreshToken = "valid-refresh-token";
        db.Users.Add(user);
        db.UserRefreshTokens.Add(new UserRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = ComputeTokenHash(refreshToken),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(1)
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var handler = CreateHandler(db);

        var result = await handler.Handle(new RefreshTokenCommand { RefreshToken = refreshToken }, CancellationToken.None);

        Assert.NotEmpty(result.Token);
        Assert.NotEmpty(result.RefreshToken);

        var tokens = await db.UserRefreshTokens.Where(x => x.UserId == user.Id).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, tokens.Count);
        Assert.Single(tokens, x => x.RevokedAt is null);
        Assert.Single(tokens, x => x.RevokedAt is not null);
    }

    [Fact]
    public async Task Handle_WithExpiredRefreshToken_ThrowsUnauthorizedAccessException()
    {
        using var db = CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "user1",
            PasswordHash = "hash"
        };

        var refreshToken = "expired-refresh-token";
        db.Users.Add(user);
        db.UserRefreshTokens.Add(new UserRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = ComputeTokenHash(refreshToken),
            CreatedAt = DateTime.UtcNow.AddDays(-3),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var handler = CreateHandler(db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.Handle(new RefreshTokenCommand { RefreshToken = refreshToken }, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WithUnknownRefreshToken_ThrowsUnauthorizedAccessException()
    {
        using var db = CreateDbContext();
        var handler = CreateHandler(db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.Handle(new RefreshTokenCommand { RefreshToken = "missing-token" }, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WithRevokedRefreshToken_ThrowsUnauthorizedAccessException()
    {
        // Arrange — seed a valid token then revoke it
        using var db = CreateDbContext();
        var user = new User { Id = Guid.NewGuid(), Username = "user1", PasswordHash = "hash" };
        var rawToken = "token-to-revoke";
        db.Users.Add(user);
        db.UserRefreshTokens.Add(new UserRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = ComputeTokenHash(rawToken),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var revokeHandler = new RevokeRefreshTokenCommandHandler(new RevokeRefreshTokenCommandValidator(), db);
        await revokeHandler.Handle(new RevokeRefreshTokenCommand { RefreshToken = rawToken }, CancellationToken.None);

        // Act & Assert — revoked token must not produce a new access token
        var refreshHandler = CreateHandler(db);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            refreshHandler.Handle(new RefreshTokenCommand { RefreshToken = rawToken }, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WithTokenExpiredByTimeProvider_ThrowsUnauthorizedAccessException()
    {
        // Arrange — seed a token whose ExpiresAt is "now" according to a fake clock
        var fakeNow = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var fakeTimeProvider = new FakeTimeProvider(fakeNow);

        using var db = CreateDbContext();
        var user = new User { Id = Guid.NewGuid(), Username = "user1", PasswordHash = "hash" };
        var rawToken = "future-expired-token";
        db.Users.Add(user);
        db.UserRefreshTokens.Add(new UserRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = ComputeTokenHash(rawToken),
            CreatedAt = fakeNow.UtcDateTime,
            // Expires in 7 days from seed time
            ExpiresAt = fakeNow.UtcDateTime.AddDays(7)
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Advance the clock past the expiry
        fakeTimeProvider.Advance(TimeSpan.FromDays(8));

        var handler = CreateHandler(db, fakeTimeProvider);

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.Handle(new RefreshTokenCommand { RefreshToken = rawToken }, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WhenRotatedTokenIsReused_RevokesAllActiveTokensOfTheUser()
    {
        using var db = CreateDbContext();
        var user = new User { Id = Guid.NewGuid(), Username = "victim", PasswordHash = "hash" };
        db.Users.Add(user);
        db.UserRefreshTokens.AddRange(
            new UserRefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = ComputeTokenHash("stolen-token"),
                CreatedAt = DateTime.UtcNow.AddHours(-2),
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                RevokedAt = DateTime.UtcNow.AddHours(-1),
                ReplacedByTokenHash = ComputeTokenHash("current-token")
            },
            new UserRefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = ComputeTokenHash("current-token"),
                CreatedAt = DateTime.UtcNow.AddHours(-1),
                ExpiresAt = DateTime.UtcNow.AddDays(1)
            });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateHandler(db).Handle(new RefreshTokenCommand { RefreshToken = "stolen-token" }, CancellationToken.None));

        Assert.False(await db.UserRefreshTokens.AnyAsync(x => x.UserId == user.Id && x.RevokedAt == null, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_WhenTokenWasRevokedByLogout_DoesNotRevokeOtherSessions()
    {
        using var db = CreateDbContext();
        var user = new User { Id = Guid.NewGuid(), Username = "user", PasswordHash = "hash" };
        db.Users.Add(user);
        db.UserRefreshTokens.AddRange(
            new UserRefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = ComputeTokenHash("logged-out-token"),
                CreatedAt = DateTime.UtcNow.AddHours(-2),
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                RevokedAt = DateTime.UtcNow.AddHours(-1)
            },
            new UserRefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = ComputeTokenHash("other-device-token"),
                CreatedAt = DateTime.UtcNow.AddHours(-1),
                ExpiresAt = DateTime.UtcNow.AddDays(1)
            });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateHandler(db).Handle(new RefreshTokenCommand { RefreshToken = "logged-out-token" }, CancellationToken.None));

        Assert.True(await db.UserRefreshTokens.AnyAsync(x => x.TokenHash == ComputeTokenHash("other-device-token") && x.RevokedAt == null, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_RotatedTokenKeepsTheKindOfSession(bool isPersistent)
    {
        var now = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
        using var db = CreateDbContext();
        var user = new User { Id = Guid.NewGuid(), Username = "user1", PasswordHash = "hash" };
        db.Users.Add(user);
        db.UserRefreshTokens.Add(new UserRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = ComputeTokenHash("session-token"),
            CreatedAt = now.UtcDateTime.AddHours(-1),
            ExpiresAt = now.UtcDateTime.AddHours(1),
            IsPersistent = isPersistent
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(db, new FakeTimeProvider(now))
            .Handle(new RefreshTokenCommand { RefreshToken = "session-token" }, TestContext.Current.CancellationToken);

        // A browser session slides by SessionExpiryHours (default 12) and never becomes a remembered one.
        var rotated = await db.UserRefreshTokens.SingleAsync(x => x.RevokedAt == null, TestContext.Current.CancellationToken);
        Assert.Equal(isPersistent, rotated.IsPersistent);
        Assert.Equal(isPersistent ? now.UtcDateTime.AddDays(14) : now.UtcDateTime.AddHours(12), rotated.ExpiresAt);
    }
}
