namespace MoneyTracker.Api.Endpoints.Auth.Contracts;

/// <param name="RememberMe">Optional, default true: long-lived session. False: short sliding browser session.</param>
public record LoginRequest(string Username, string Password, bool RememberMe = true);
