namespace MoneyTracker.BusinessLogic.Features.Auth.Options;

public class RefreshTokenOptions
{
    public const string SectionName = "Auth:RefreshToken";

    /// <summary>Lifetime of a "Remember me" session, renewed at every rotation.</summary>
    public int ExpiryDays { get; set; } = 14;

    /// <summary>
    /// Lifetime of a session opened without "Remember me", renewed at every rotation:
    /// the session ends after this much inactivity even if the browser never signs out.
    /// </summary>
    public int SessionExpiryHours { get; set; } = 12;

    public DateTime GetExpiry(bool isPersistent, DateTime nowUtc) =>
        isPersistent ? nowUtc.AddDays(ExpiryDays) : nowUtc.AddHours(SessionExpiryHours);
}
