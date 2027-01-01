using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MoneyTracker.Api.ExtensionMethods;
using Xunit;

namespace MoneyTracker.Api.Tests.Integration;

/// <summary>
/// Verifies that the API host fails fast on invalid startup configuration
/// rather than starting in a broken state.
/// </summary>
/// <remarks>
/// The invalid cases build the application with the same registrations as Program.cs and run the
/// ValidateOnStart validators through <see cref="IAsyncStartupValidator"/>, which is what the host runs on start.
/// Starting a full WebApplicationFactory host for them is not reliable: when the entry point fails,
/// ASP.NET Core 11 may dispose the host before the factory reads it, surfacing an ObjectDisposedException
/// instead of the validation error.
/// </remarks>
public sealed class StartupValidationIntegrationTests
{
    [Fact]
    public Task Host_WhenJwtKeyIsMissing_ThrowsOnBuild() =>
        AssertStartupValidationFails(config => config["Jwt:Key"] = null, "Jwt:Key is required.");

    [Fact]
    public Task Host_WhenJwtKeyIsTooShort_ThrowsOnBuild() =>
        // 9 bytes: below the 32-byte minimum.
        AssertStartupValidationFails(config => config["Jwt:Key"] = "short-key", "Jwt:Key must be at least 32 bytes.");

    [Fact]
    public Task Host_WhenJwtIssuerIsMissing_ThrowsOnBuild() =>
        AssertStartupValidationFails(config => config["Jwt:Issuer"] = null, "Jwt:Issuer is required.");

    [Fact]
    public Task Host_WhenJwtAudienceIsMissing_ThrowsOnBuild() =>
        AssertStartupValidationFails(config => config["Jwt:Audience"] = null, "Jwt:Audience is required.");

    [Fact]
    public Task Host_WhenJwtExpiryIsZero_ThrowsOnBuild() =>
        AssertStartupValidationFails(config => config["Jwt:ExpiryMinutes"] = "0", "Jwt:ExpiryMinutes must be greater than 0.");

    [Fact]
    public Task Host_WhenLoginProtectionMaxAttemptsIsZero_ThrowsOnBuild() =>
        AssertStartupValidationFails(
            config => config["Security:LoginProtection:MaxFailedAttempts"] = "0",
            "Security:LoginProtection:MaxFailedAttempts must be at least 1.");

    [Fact]
    public Task Host_WhenLoginProtectionLockoutMinutesIsZero_ThrowsOnBuild() =>
        AssertStartupValidationFails(
            config => config["Security:LoginProtection:LockoutMinutes"] = "0",
            "Security:LoginProtection:LockoutMinutes must be at least 1.");

    [Fact]
    public Task Host_WhenPasswordPolicyMinLengthBelowEight_ThrowsOnBuild() =>
        AssertStartupValidationFails(
            config => config["Auth:PasswordPolicy:MinimumLength"] = "7",
            "Auth:PasswordPolicy:MinimumLength must be at least 8.");

    [Fact]
    public Task Host_WhenPasswordPolicyMaxLengthBelowMin_ThrowsOnBuild() =>
        AssertStartupValidationFails(
            config =>
            {
                config["Auth:PasswordPolicy:MinimumLength"] = "12";
                config["Auth:PasswordPolicy:MaximumLength"] = "10";
            },
            "Auth:PasswordPolicy:MaximumLength must be greater or equal to minimum length.");

    [Fact]
    public Task Host_WhenRefreshTokenExpiryIsZero_ThrowsOnBuild() =>
        AssertStartupValidationFails(
            config => config["Auth:RefreshToken:ExpiryDays"] = "0",
            "Auth:RefreshToken:ExpiryDays must be at least 1.");

    [Fact]
    public Task Host_WhenRefreshTokenSessionExpiryIsZero_ThrowsOnBuild() =>
        AssertStartupValidationFails(
            config => config["Auth:RefreshToken:SessionExpiryHours"] = "0",
            "Auth:RefreshToken:SessionExpiryHours must be at least 1.");

    [Fact]
    public async Task Host_WhenValidConfigProvided_PassesStartupValidation()
    {
        await using var app = BuildApp(_ => { });

        await app.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Host_WhenValidConfigProvided_StartsSuccessfully()
    {
        // Verifies the baseline factory starts cleanly (smoke test).
        using var factory = new ApiWebFactory();
        var client = factory.CreateClient();
        Assert.NotNull(client);
    }

    private static async Task AssertStartupValidationFails(Action<Dictionary<string, string?>> overrideConfig, string expectedFailure)
    {
        await using var app = BuildApp(overrideConfig);
        var validator = app.Services.GetRequiredService<IAsyncStartupValidator>();

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => validator.ValidateAsync(TestContext.Current.CancellationToken));
        Assert.Contains(exception.Failures, failure => failure.Contains(expectedFailure, StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds the API with the registrations of Program.cs, starting from the valid baseline config
    /// of <see cref="ApiWebFactory"/> with the caller's overrides applied on top.
    /// </summary>
    private static WebApplication BuildApp(Action<Dictionary<string, string?>> overrideConfig)
    {
        var settings = new Dictionary<string, string?>(ApiWebFactory.BaselineSettings);
        overrideConfig(settings);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            // Development keeps CORS open and skips Azure Key Vault, as in ApiWebFactory.
            EnvironmentName = Environments.Development,
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddApiApplicationServices();

        return builder.Build();
    }
}
