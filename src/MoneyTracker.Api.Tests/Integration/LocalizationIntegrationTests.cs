using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MoneyTracker.Api.Tests.Integration;

/// <summary>
/// Error messages follow the Accept-Language header (English by default, Italian on request).
/// </summary>
public sealed class LocalizationIntegrationTests : IDisposable
{
    private readonly ApiWebFactory _factory = new();
    private readonly HttpClient _client;

    public LocalizationIntegrationTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Theory]
    [InlineData(null, "Username is required.", "One or more validation errors occurred.")]
    [InlineData("en-US,en;q=0.9", "Username is required.", "One or more validation errors occurred.")]
    [InlineData("it", "Il nome utente è obbligatorio.", "Uno o più dati non sono validi.")]
    [InlineData("it-IT,it;q=0.9,en;q=0.8", "Il nome utente è obbligatorio.", "Uno o più dati non sono validi.")]
    [InlineData("de-DE", "Username is required.", "One or more validation errors occurred.")]
    public async Task ValidationErrors_FollowAcceptLanguage(string? acceptLanguage, string expectedMessage, string expectedTitle)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { username = "", password = "Secret#123" })
        };
        if (acceptLanguage is not null)
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(expectedTitle, body.RootElement.GetProperty("title").GetString());
        var messages = body.RootElement.GetProperty("errors").EnumerateObject()
            .SelectMany(e => e.Value.EnumerateArray().Select(v => v.GetString()))
            .ToList();
        Assert.Contains(expectedMessage, messages);
    }
}
