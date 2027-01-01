using Microsoft.EntityFrameworkCore;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Auth.ExtensionMethods;

internal static class RefreshTokenRevocationExtensions
{
    /// <summary>
    /// Marks every still-active refresh token of the user as revoked (changes are tracked, not saved).
    /// </summary>
    public static async Task<int> RevokeActiveRefreshTokensAsync(
        this MoneyTrackerDbContext dbContext,
        Guid userId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var activeTokens = await dbContext.UserRefreshTokens
            .Where(x => x.UserId == userId && x.RevokedAt == null && x.ExpiresAt > nowUtc)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
            token.RevokedAt = nowUtc;

        return activeTokens.Count;
    }
}
