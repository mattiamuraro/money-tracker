namespace MoneyTracker.BusinessLogic.Features.Auth.Register;

public class RegisterCommand
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>"Remember me": long-lived session. Otherwise a short sliding browser session.</summary>
    public bool RememberMe { get; set; } = true;
}
