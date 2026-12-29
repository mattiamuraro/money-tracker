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
    public async Task Preview_HonoursSheetSelection_FromQuery()
    {
        await AuthenticateAsync();
        var ct = TestContext.Current.CancellationToken;

        using var workbook = new XLWorkbook();
        foreach (var name in new[] { "Novembre 2026", "Dicembre 2026", "Proiezioni 2027" })
        {
            var sheet = workbook.Worksheets.Add(name);
            string[] headers = ["Data", "Tipo", "Descrizione", "Importo"];
            for (var i = 0; i < headers.Length; i++)
                sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Cell(2, 1).Value = new DateTime(2026, 11, 1);
            sheet.Cell(2, 2).Value = "Entrata";
            sheet.Cell(2, 3).Value = $"Voce {name}";
            sheet.Cell(2, 4).Value = 10;
        }
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        var response = await _client.PostAsync(
            "/api/v1/imports/transactions/preview?sheets=Novembre%202026&sheets=Dicembre%202026",
            Xlsx(stream.ToArray()), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var preview = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        Assert.Equal(2, preview.RootElement.GetProperty("totalRows").GetInt32());
        var statuses = preview.RootElement.GetProperty("sheets").EnumerateArray()
            .Select(s => (s.GetProperty("name").GetString(), s.GetProperty("status").GetString()))
            .ToList();
        Assert.Equal([("Novembre 2026", "included"), ("Dicembre 2026", "included"), ("Proiezioni 2027", "excluded")], statuses);
    }

    [Fact]
    public async Task Preview_AppliesCategoryMappings_FromQuery_And_RejectsInvalidJson()
    {
        await AuthenticateAsync();
        var ct = TestContext.Current.CancellationToken;
        var marker = Guid.NewGuid().ToString("N")[..6];

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Movimenti");
        string[] headers = ["Data", "Tipo", "Descrizione", "Importo", "Categoria"];
        for (var i = 0; i < headers.Length; i++)
            sheet.Cell(1, i + 1).Value = headers[i];
        sheet.Cell(2, 1).Value = new DateTime(2018, 3, 1);
        sheet.Cell(2, 2).Value = "Spesa";
        sheet.Cell(2, 3).Value = "Pizza";
        sheet.Cell(2, 4).Value = 25;
        sheet.Cell(2, 5).Value = $"Pizz {marker}";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var file = stream.ToArray();

        var mappings = Uri.EscapeDataString($$"""[{"source":"Pizz {{marker}}","newCategoryName":"Ristoranti {{marker}}"}]""");
        var response = await _client.PostAsync($"/api/v1/imports/transactions/preview?categoryMappings={mappings}", Xlsx(file), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var preview = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal($"Ristoranti {marker}", Assert.Single(preview.RootElement.GetProperty("newCategories").EnumerateArray()).GetString());
            var unmatched = Assert.Single(preview.RootElement.GetProperty("unmatchedCategories").EnumerateArray());
            Assert.Equal($"Pizz {marker}", unmatched.GetProperty("name").GetString());
        }

        var invalid = await _client.PostAsync("/api/v1/imports/transactions/preview?categoryMappings=%7Bnot-json", Xlsx(file), ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    private static MultipartFormDataContent Multipart(byte[] file, string? options)
    {
        var form = new MultipartFormDataContent { { Xlsx(file), "file", "history.xlsx" } };
        if (options is not null)
            form.Add(new StringContent(options), "options");
        return form;
    }

    [Fact]
    public async Task Multipart_AppliesRowCorrections_And_ImportsTheFixedRows()
    {
        await AuthenticateAsync();
        var ct = TestContext.Current.CancellationToken;
        var marker = Guid.NewGuid().ToString("N")[..6];

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Movimenti");
        string[] headers = ["Data", "Tipo", "Descrizione", "Importo", "Categoria"];
        for (var i = 0; i < headers.Length; i++)
            sheet.Cell(1, i + 1).Value = headers[i];
        sheet.Cell(2, 1).Value = "non è una data";
        sheet.Cell(2, 2).Value = "Spesa";
        sheet.Cell(2, 3).Value = $"Corretta {marker}";
        sheet.Cell(2, 4).Value = 12.5;
        sheet.Cell(2, 5).Value = $"Cat {marker}";
        sheet.Cell(3, 1).Value = "boh";
        sheet.Cell(3, 2).Value = "Spesa";
        sheet.Cell(3, 3).Value = $"Saltata {marker}";
        sheet.Cell(3, 4).Value = 1;
        sheet.Cell(3, 5).Value = $"Cat {marker}";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var file = stream.ToArray();

        var options = $$"""
            {
              "rowCorrections": [
                { "sheet": "Movimenti", "rowNumber": 2, "type": "expense", "date": "2017-06-01", "description": "Corretta {{marker}}", "amount": 12.5, "category": "Cat {{marker}}" },
                { "sheet": "Movimenti", "rowNumber": 3, "skip": true }
              ]
            }
            """;

        var previewResponse = await _client.PostAsync("/api/v1/imports/transactions/preview", Multipart(file, options), ct);
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        using (var preview = JsonDocument.Parse(await previewResponse.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal(0, preview.RootElement.GetProperty("invalidCount").GetInt32());
            Assert.Equal(1, preview.RootElement.GetProperty("skippedCount").GetInt32());
            Assert.True(preview.RootElement.GetProperty("rows")[0].GetProperty("isCorrected").GetBoolean());
        }

        var importResponse = await _client.PostAsync("/api/v1/imports/transactions", Multipart(file, options), ct);
        Assert.Equal(HttpStatusCode.OK, importResponse.StatusCode);
        using var result = JsonDocument.Parse(await importResponse.Content.ReadAsStringAsync(ct));
        Assert.Equal(1, result.RootElement.GetProperty("importedExpenses").GetInt32());
        Assert.Equal(1, result.RootElement.GetProperty("skippedByUser").GetInt32());

        var invalid = await _client.PostAsync("/api/v1/imports/transactions/preview", Multipart(file, "{not json"), ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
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
