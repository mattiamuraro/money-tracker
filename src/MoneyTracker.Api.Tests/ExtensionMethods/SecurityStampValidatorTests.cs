using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.Api.ExtensionMethods;
using MoneyTracker.BusinessLogic.Features.Auth;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using Xunit;

namespace MoneyTracker.Api.Tests.ExtensionMethods;

public class SecurityStampValidatorTests
{
    private static MoneyTrackerDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoneyTrackerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ClaimsPrincipal Principal(Guid? userId, Guid? stamp)
    {
        var claims = new List<Claim>();
        if (userId is not null) claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
        if (stamp is not null) claims.Add(new Claim(AuthAuthorization.SecurityStampClaimType, stamp.Value.ToString()));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
    }

    private static async Task<User> SeedUserAsync(MoneyTrackerDbContext db)
    {
        var user = new User { Id = Guid.NewGuid(), Username = "user", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task ValidateAsync_ReturnsNull_WhenStampMatches()
    {
        using var db = CreateDbContext();
        var user = await SeedUserAsync(db);

        var error = await SecurityStampValidator.ValidateAsync(Principal(user.Id, user.SecurityStamp), db, CancellationToken.None);

        Assert.Null(error);
    }

    [Fact]
    public async Task ValidateAsync_ReturnsError_WhenStampChanged()
    {
        using var db = CreateDbContext();
        var user = await SeedUserAsync(db);
        var oldStamp = user.SecurityStamp;
        user.SecurityStamp = Guid.NewGuid();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var error = await SecurityStampValidator.ValidateAsync(Principal(user.Id, oldStamp), db, CancellationToken.None);

        Assert.NotNull(error);
    }

    [Fact]
    public async Task ValidateAsync_ReturnsError_WhenStampClaimIsMissing()
    {
        using var db = CreateDbContext();
        var user = await SeedUserAsync(db);

        var error = await SecurityStampValidator.ValidateAsync(Principal(user.Id, null), db, CancellationToken.None);

        Assert.NotNull(error);
    }

    [Fact]
    public async Task ValidateAsync_ReturnsError_WhenUserDoesNotExist()
    {
        using var db = CreateDbContext();

        var error = await SecurityStampValidator.ValidateAsync(Principal(Guid.NewGuid(), Guid.NewGuid()), db, CancellationToken.None);

        Assert.NotNull(error);
    }
}
