namespace MoneyTracker.Data;

public class UserRefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = default!;

    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    /// <summary>
    /// True for "Remember me" sessions (long expiry); false for browser sessions, which get a short
    /// sliding expiry so that an abandoned session does not stay usable for long. Inherited on rotation.
    /// </summary>
    public bool IsPersistent { get; set; } = true;
}
