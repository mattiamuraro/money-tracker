using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using MoneyTracker.Api.ExtensionMethods;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using MoneyTracker.BusinessLogic.Features.Imports.GetTransactionImportTemplate;
using MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;
using MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;

namespace MoneyTracker.Api.Endpoints.Imports;

/// <summary>
/// Bulk import of historical transactions from an Excel file, up to <see cref="TransactionImportFormat.MaxFileSizeBytes"/>.
/// <para>
/// Preferred: <c>multipart/form-data</c> with a <c>file</c> part and an optional <c>options</c> part holding
/// <see cref="ImportRequestOptions"/> as JSON (sheets, category mappings, row corrections, possible duplicates).
/// </para>
/// <para>
/// Also accepted: the file as the raw request body, with the repeatable <c>sheets</c> query parameter,
/// <c>categoryMappings</c> (JSON array of <c>{ source, categoryId?, newCategoryName? }</c>) and <c>includePossibleDuplicates</c>.
/// </para>
/// </summary>
public static class ImportEndpoints
{
    internal const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    internal static WebApplication AddImportApis(this WebApplication app)
    {
        var group = app.MapApiGroup(ApiRoutes.Imports, "Imports")
            .RequireReadAccess();

        group.MapGet("/transactions/template", static async ([FromServices] IHandler<GetTransactionImportTemplateQuery, byte[]> handler, CancellationToken cancellationToken) =>
            {
                var content = await handler.Handle(new GetTransactionImportTemplateQuery(), cancellationToken);
                return Results.File(content, XlsxContentType, "money-tracker-import.xlsx");
            })
            .WithName("GetTransactionImportTemplate")
            .WithDescription("Downloads an empty Excel template for the transaction import, in the request language")
            .Produces(StatusCodes.Status200OK, contentType: XlsxContentType)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/transactions/preview", static async (HttpRequest request, [FromServices] IHandler<PreviewTransactionImportQuery, TransactionImportPreviewDto> handler, [FromQuery] string[]? sheets, [FromQuery] string? categoryMappings, CancellationToken cancellationToken) =>
            {
                var (upload, error) = await ReadUploadAsync(request, sheets, categoryMappings, null, cancellationToken);
                if (error is not null)
                    return error;

                var options = upload!.Options;
                var preview = await handler.Handle(
                    new PreviewTransactionImportQuery(upload.Content, options.Sheets, options.CategoryMappings, options.RowCorrections),
                    cancellationToken);
                return Results.Ok(preview);
            })
            .WithName("PreviewTransactionImport")
            .WithDescription("Parses an Excel file and shows what would be imported, without saving anything")
            .Accepts<byte[]>("multipart/form-data", XlsxContentType, "application/octet-stream")
            .Produces<TransactionImportPreviewDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/transactions", static async (HttpRequest request, [FromServices] IHandler<ImportTransactionsCommand, TransactionImportResultDto> handler, [FromQuery] bool? includePossibleDuplicates, [FromQuery] string[]? sheets, [FromQuery] string? categoryMappings, CancellationToken cancellationToken) =>
            {
                var (upload, error) = await ReadUploadAsync(request, sheets, categoryMappings, includePossibleDuplicates, cancellationToken);
                if (error is not null)
                    return error;

                var options = upload!.Options;
                var result = await handler.Handle(
                    new ImportTransactionsCommand(
                        upload.Content,
                        options.IncludePossibleDuplicates ?? false,
                        options.Sheets,
                        options.CategoryMappings,
                        options.RowCorrections),
                    cancellationToken);
                return Results.Ok(result);
            })
            .RequireWriteAccess()
            .WithName("ImportTransactions")
            .WithDescription("Imports all valid rows of an Excel file in a single transaction; rows imported before are skipped")
            .Accepts<byte[]>("multipart/form-data", XlsxContentType, "application/octet-stream")
            .Produces<TransactionImportResultDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }

    /// <summary>Room for the <c>options</c> part and the multipart boundaries on top of the file.</summary>
    private const long MultipartOverheadBytes = 1024 * 1024;

    /// <summary>Reads the file and the options from a multipart form, or from the raw body and the query string.</summary>
    internal static async Task<(ImportUpload? Upload, IResult? Error)> ReadUploadAsync(
        HttpRequest request,
        string[]? sheets,
        string? categoryMappings,
        bool? includePossibleDuplicates,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            if (!TryParseMappings(categoryMappings, out var mappings))
                return (null, InvalidMappings());

            var content = await ReadFileAsync(request, cancellationToken);
            if (content is null)
                return (null, FileTooLarge());

            var queryOptions = new ImportRequestOptions
            {
                Sheets = sheets,
                CategoryMappings = mappings,
                IncludePossibleDuplicates = includePossibleDuplicates
            };
            return (new ImportUpload(content, queryOptions), null);
        }

        const long limit = TransactionImportFormat.MaxFileSizeBytes;
        var sizeFeature = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false })
            sizeFeature.MaxRequestBodySize = limit + MultipartOverheadBytes;
        if (request.ContentLength > limit + MultipartOverheadBytes)
            return (null, FileTooLarge());

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return (null, FileTooLarge());
        }
        catch (InvalidDataException)
        {
            return (null, InvalidOptions());
        }

        var file = form.Files.GetFile("file");
        if (file is not null && file.Length > limit)
            return (null, FileTooLarge());

        ImportRequestOptions options;
        try
        {
            options = string.IsNullOrWhiteSpace(form["options"])
                ? new ImportRequestOptions()
                : JsonSerializer.Deserialize<ImportRequestOptions>(form["options"].ToString(), MappingJsonOptions) ?? new ImportRequestOptions();
        }
        catch (JsonException)
        {
            return (null, InvalidOptions());
        }

        byte[] bytes = [];
        if (file is not null)
        {
            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, cancellationToken);
            bytes = buffer.ToArray();
        }

        return (new ImportUpload(bytes, options), null);
    }

    /// <summary>Reads the body, raising the server-wide body limit for this request only. Returns null when the file is too large.</summary>
    internal static async Task<byte[]?> ReadFileAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        const long limit = TransactionImportFormat.MaxFileSizeBytes;

        var sizeFeature = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false })
            sizeFeature.MaxRequestBodySize = limit + 1;

        if (request.ContentLength > limit)
            return null;

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > limit)
                return null;
            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static readonly JsonSerializerOptions MappingJsonOptions = new(JsonSerializerDefaults.Web);

    internal static bool TryParseMappings(string? json, out IReadOnlyList<CategoryMapping>? mappings)
    {
        mappings = null;
        if (string.IsNullOrWhiteSpace(json))
            return true;

        try
        {
            mappings = JsonSerializer.Deserialize<List<CategoryMapping>>(json, MappingJsonOptions);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static IResult InvalidOptions()
        => Results.Problem(Messages.Get("ImportOptionsInvalid"), statusCode: StatusCodes.Status400BadRequest);

    private static IResult InvalidMappings()
        => Results.Problem(Messages.Get("ImportCategoryMappingsInvalid"), statusCode: StatusCodes.Status400BadRequest);

    private static IResult FileTooLarge()
        => Results.Problem(
            Messages.Get("ImportFileTooLarge", TransactionImportFormat.MaxFileSizeBytes / (1024 * 1024)),
            statusCode: StatusCodes.Status413PayloadTooLarge);
}

/// <summary>Options of a multipart import request (the <c>options</c> part, JSON).</summary>
public sealed class ImportRequestOptions
{
    /// <summary>Sheets to import; null or empty means every readable sheet.</summary>
    public IReadOnlyList<string>? Sheets { get; init; }
    public IReadOnlyList<CategoryMapping>? CategoryMappings { get; init; }
    /// <summary>Rows fixed or skipped in the app.</summary>
    public IReadOnlyList<RowCorrection>? RowCorrections { get; init; }
    /// <summary>Only for the import: also store rows that look like existing transactions.</summary>
    public bool? IncludePossibleDuplicates { get; init; }
}

internal sealed record ImportUpload(byte[] Content, ImportRequestOptions Options);
