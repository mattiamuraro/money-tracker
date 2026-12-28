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
/// Bulk import of historical transactions from an Excel file.
/// The file is sent as the raw request body (not multipart), up to <see cref="TransactionImportFormat.MaxFileSizeBytes"/>.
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

        group.MapPost("/transactions/preview", static async (HttpRequest request, [FromServices] IHandler<PreviewTransactionImportQuery, TransactionImportPreviewDto> handler, CancellationToken cancellationToken) =>
            {
                var content = await ReadFileAsync(request, cancellationToken);
                if (content is null)
                    return FileTooLarge();

                var preview = await handler.Handle(new PreviewTransactionImportQuery(content), cancellationToken);
                return Results.Ok(preview);
            })
            .WithName("PreviewTransactionImport")
            .WithDescription("Parses an Excel file and shows what would be imported, without saving anything")
            .Accepts<byte[]>(XlsxContentType, "application/octet-stream")
            .Produces<TransactionImportPreviewDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPost("/transactions", static async (HttpRequest request, [FromServices] IHandler<ImportTransactionsCommand, TransactionImportResultDto> handler, [FromQuery] bool? includePossibleDuplicates, CancellationToken cancellationToken) =>
            {
                var content = await ReadFileAsync(request, cancellationToken);
                if (content is null)
                    return FileTooLarge();

                var result = await handler.Handle(new ImportTransactionsCommand(content, includePossibleDuplicates ?? false), cancellationToken);
                return Results.Ok(result);
            })
            .RequireWriteAccess()
            .WithName("ImportTransactions")
            .WithDescription("Imports all valid rows of an Excel file in a single transaction; rows imported before are skipped")
            .Accepts<byte[]>(XlsxContentType, "application/octet-stream")
            .Produces<TransactionImportResultDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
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

    private static IResult FileTooLarge()
        => Results.Problem(
            Messages.Get("ImportFileTooLarge", TransactionImportFormat.MaxFileSizeBytes / (1024 * 1024)),
            statusCode: StatusCodes.Status413PayloadTooLarge);
}
