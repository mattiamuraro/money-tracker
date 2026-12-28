using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using Xunit;

namespace MoneyTracker.Api.Tests.Integration;

/// <summary>
/// End-to-end flow of the Excel import: download template, fill it, preview, import, re-import.
/// </summary>
public sealed class TransactionImportIntegrationTests : IDisposable
{
    private const string Username = "importtest@example.com";
    private const string Password = "ImportTest#123";
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly ApiWebFactory _factory = new();
    private readonly HttpClient _client;

    public TransactionImportIntegrationTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task AuthenticateAsync()
    {
        await _factory.SeedTestUserAsync(_client, Username, Password);
        var response = await _client.PostAsync("/api/v1/auth/login",
            JsonContent.Create(new { username = Username, password = Password }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("token").GetString());
    }

    private static ByteArrayContent Xlsx(byte[] content)
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(XlsxContentType);
        return body;
    }

    [Theory]
    [InlineData("/api/v1/imports/transactions/preview")]
    [InlineData("/api/v1/imports/transactions")]
    public async Task ImportEndpoints_RequireAuth(string path)
    {
        var response = await _client.PostAsync(path, Xlsx([1, 2, 3]), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Template_Preview_Import_And_Reimport()
    {
        await AuthenticateAsync();
        var ct = TestContext.Current.CancellationToken;
        var marker = Guid.NewGuid().ToString("N")[..8];

        // 1. Template in Italian
        using var templateRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/imports/transactions/template");
        templateRequest.Headers.TryAddWithoutValidation("Accept-Language", "it-IT");
        var templateResponse = await _client.SendAsync(templateRequest, ct);
        Assert.Equal(HttpStatusCode.OK, templateResponse.StatusCode);
        Assert.Equal(XlsxContentType, templateResponse.Content.Headers.ContentType?.MediaType);

        // 2. Fill it in
        using var workbook = new XLWorkbook(new MemoryStream(await templateResponse.Content.ReadAsByteArrayAsync(ct)));
        var sheet = workbook.Worksheet("Movimenti");
        Assert.Equal("Data", sheet.Cell(1, 1).GetString());
        sheet.Cell(2, 1).Value = new DateTime(2019, 5, 2);
        sheet.Cell(2, 2).Value = "Spesa";
        sheet.Cell(2, 3).Value = $"Spesa {marker}";
        sheet.Cell(2, 4).Value = 42.5;
        sheet.Cell(2, 5).Value = $"Cat {marker}";
        sheet.Cell(3, 1).Value = new DateTime(2019, 5, 27);
        sheet.Cell(3, 2).Value = "Entrata";
        sheet.Cell(3, 3).Value = $"Stipendio {marker}";
        sheet.Cell(3, 4).Value = 1500;
        using var filled = new MemoryStream();
        workbook.SaveAs(filled);
        var file = filled.ToArray();

        // 3. Preview
        var previewResponse = await _client.PostAsync("/api/v1/imports/transactions/preview", Xlsx(file), ct);
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        using (var preview = JsonDocument.Parse(await previewResponse.Content.ReadAsStringAsync(ct)))
        {
            var root = preview.RootElement;
            Assert.Equal(2, root.GetProperty("validCount").GetInt32());
            Assert.Equal(0, root.GetProperty("invalidCount").GetInt32());
            Assert.Equal($"Cat {marker}", Assert.Single(root.GetProperty("newCategories").EnumerateArray()).GetString());
            Assert.Equal("2019-05-02", root.GetProperty("rows")[0].GetProperty("date").GetString());
            Assert.Equal("expense", root.GetProperty("rows")[0].GetProperty("type").GetString());
        }

        // 4. Import
        var importResponse = await _client.PostAsync("/api/v1/imports/transactions", Xlsx(file), ct);
        Assert.Equal(HttpStatusCode.OK, importResponse.StatusCode);
        using (var result = JsonDocument.Parse(await importResponse.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal(1, result.RootElement.GetProperty("importedExpenses").GetInt32());
            Assert.Equal(1, result.RootElement.GetProperty("importedIncomes").GetInt32());
        }

        var payments = await _client.GetStringAsync($"/api/v1/payments?month=2019-05&descriptionFilter=Spesa%20{marker}", ct);
        Assert.Contains(marker, payments);

        // 5. Same file again: nothing new
        var again = await _client.PostAsync("/api/v1/imports/transactions", Xlsx(file), ct);
        using var againResult = JsonDocument.Parse(await again.Content.ReadAsStringAsync(ct));
        Assert.Equal(0, againResult.RootElement.GetProperty("importedExpenses").GetInt32());
        Assert.Equal(2, againResult.RootElement.GetProperty("skippedAlreadyImported").GetInt32());
    }

    [Fact]
    public async Task Import_ReturnsLocalizedValidationProblem_When_RowsAreInvalid()
    {
        await AuthenticateAsync();
        var ct = TestContext.Current.CancellationToken;

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Movimenti");
        string[] headers = ["Data", "Tipo", "Descrizione", "Importo"];
        for (var i = 0; i < headers.Length; i++)
            sheet.Cell(1, i + 1).Value = headers[i];
        sheet.Cell(2, 1).Value = "non una data";
        sheet.Cell(2, 2).Value = "Entrata";
        sheet.Cell(2, 3).Value = "X";
        sheet.Cell(2, 4).Value = 10;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/imports/transactions") { Content = Xlsx(stream.ToArray()) };
        request.Headers.TryAddWithoutValidation("Accept-Language", "it");
        var response = await _client.SendAsync(request, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(ct);
        Assert.Contains("Riga 2", body);
        Assert.Contains("righe non valide", body);
    }

    [Fact]
    public async Task Preview_Returns413_When_FileIsTooLarge()
    {
        await AuthenticateAsync();

        var response = await _client.PostAsync(
            "/api/v1/imports/transactions/preview",
            Xlsx(new byte[6 * 1024 * 1024]),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
}
