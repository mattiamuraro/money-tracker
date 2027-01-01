using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Features.Auth;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.Api.ExtensionMethods;

/// <summary>
/// Rejects access tokens whose security stamp no longer matches the user's current one
/// (e.g. issued before a password change), or whose user no longer exists.
/// </summary>
public static class SecurityStampValidator
{
    /// <summary>
    /// Returns an error message when the principal must be rejected, or <c>null</c> when it is valid.
    /// </summary>
    public static async Task<string?> ValidateAsync(
        ClaimsPrincipal? principal,
        MoneyTrackerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var userIdClaim = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var stampClaim = principal?.FindFirstValue(AuthAuthorization.SecurityStampClaimType);

        if (!Guid.TryParse(userIdClaim, out var userId) || !Guid.TryParse(stampClaim, out var tokenStamp))
            return "Invalid token claims.";

        var currentStamp = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => (Guid?)u.SecurityStamp)
            .FirstOrDefaultAsync(cancellationToken);

        return currentStamp == tokenStamp ? null : "Token has been revoked.";
    }
}
