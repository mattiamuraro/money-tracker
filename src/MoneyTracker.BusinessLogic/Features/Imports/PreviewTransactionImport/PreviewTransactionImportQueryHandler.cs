using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;

public sealed class PreviewTransactionImportQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<PreviewTransactionImportQuery, TransactionImportPreviewDto>
{
    public async Task<TransactionImportPreviewDto> Handle(PreviewTransactionImportQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var file = TransactionImportReader.Read(request.Content);
        var analysis = await TransactionImportAnalyzer.AnalyzeAsync(dbContext, file, cancellationToken);

        if (analysis.FileErrors.Count > 0)
            return new TransactionImportPreviewDto { FileErrors = analysis.FileErrors, SkippedSheets = analysis.File.SkippedSheets };

        var toImport = analysis.Rows.Where(r => r.Status == ImportRowStatus.Valid).Select(r => r.Row).ToList();
        var dated = analysis.Rows.Where(r => r.Row.Date.HasValue).Select(r => r.Row.Date!.Value).ToList();

        return new TransactionImportPreviewDto
        {
            Rows = analysis.Rows.Select(ToDto).ToList(),
            NewCategories = analysis.NewCategories,
            Sheets = analysis.File.Sheets.Select(s => new TransactionImportSheetDto { Name = s.Name, RowCount = s.RowCount }).ToList(),
            SkippedSheets = analysis.File.SkippedSheets,
            TotalRows = analysis.Rows.Count,
            ValidCount = toImport.Count,
            InvalidCount = analysis.Rows.Count(r => r.Status == ImportRowStatus.Invalid),
            AlreadyImportedCount = analysis.Rows.Count(r => r.Status == ImportRowStatus.AlreadyImported),
            PossibleDuplicateCount = analysis.Rows.Count(r => r.Status == ImportRowStatus.PossibleDuplicate),
            ExpenseCount = toImport.Count(r => r.Type == ImportTransactionType.Expense),
            IncomeCount = toImport.Count(r => r.Type == ImportTransactionType.Income),
            ExpenseTotal = toImport.Where(r => r.Type == ImportTransactionType.Expense).Sum(r => r.Amount!.Value),
            IncomeTotal = toImport.Where(r => r.Type == ImportTransactionType.Income).Sum(r => r.Amount!.Value),
            FromDate = dated.Count == 0 ? null : dated.Min(),
            ToDate = dated.Count == 0 ? null : dated.Max()
        };
    }

    private static TransactionImportRowDto ToDto(AnalyzedImportRow analyzed) => new()
    {
        Sheet = analyzed.Row.Sheet,
        RowNumber = analyzed.Row.RowNumber,
        Type = analyzed.Row.Type switch
        {
            ImportTransactionType.Expense => "expense",
            ImportTransactionType.Income => "income",
            _ => null
        },
        Date = analyzed.Row.Date,
        Description = analyzed.Row.Description,
        Amount = analyzed.Row.Amount,
        Category = analyzed.ExistingCategory?.Name ?? analyzed.Row.Category,
        IsNewCategory = analyzed.Status != ImportRowStatus.Invalid
            && analyzed.Row.Type == ImportTransactionType.Expense
            && analyzed.ExistingCategory is null,
        IsOneShot = analyzed.Row.IsOneShot,
        Status = analyzed.Status switch
        {
            ImportRowStatus.Valid => "valid",
            ImportRowStatus.Invalid => "invalid",
            ImportRowStatus.AlreadyImported => "alreadyImported",
            _ => "possibleDuplicate"
        },
        Errors = analyzed.Row.Errors
    };
}
