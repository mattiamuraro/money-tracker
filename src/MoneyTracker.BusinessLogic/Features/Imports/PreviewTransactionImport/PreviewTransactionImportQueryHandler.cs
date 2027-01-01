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

        var file = RowCorrections.Apply(TransactionImportReader.Read(request.Content, request.Sheets), request.RowCorrections);
        var analysis = await TransactionImportAnalyzer.AnalyzeAsync(dbContext, file, request.CategoryMappings, cancellationToken);

        if (analysis.FileErrors.Count > 0)
            return new TransactionImportPreviewDto { FileErrors = analysis.FileErrors, Sheets = ToSheetDtos(analysis.File) };

        var toImport = analysis.Rows.Where(r => r.Status == ImportRowStatus.Valid).Select(r => r.Row).ToList();
        var dated = analysis.Rows.Where(r => r.Row.Date.HasValue).Select(r => r.Row.Date!.Value).ToList();

        return new TransactionImportPreviewDto
        {
            Rows = analysis.Rows.Select(ToDto).ToList(),
            NewCategories = analysis.NewCategories,
            UnmatchedCategories = analysis.UnmatchedCategories.Select(u => new UnmatchedCategoryDto
            {
                Name = u.Name,
                RowCount = u.RowCount,
                SuggestedCategoryId = u.Suggestion?.Id,
                SuggestedCategoryName = u.Suggestion?.Name,
                MappedCategoryId = u.MappedTo?.Id,
                NewCategoryName = u.NewCategoryName
            }).ToList(),
            Sheets = ToSheetDtos(analysis.File),
            TotalRows = analysis.Rows.Count,
            ValidCount = toImport.Count,
            InvalidCount = analysis.Rows.Count(r => r.Status == ImportRowStatus.Invalid),
            AlreadyImportedCount = analysis.Rows.Count(r => r.Status == ImportRowStatus.AlreadyImported),
            PossibleDuplicateCount = analysis.Rows.Count(r => r.Status == ImportRowStatus.PossibleDuplicate),
            SkippedCount = analysis.Rows.Count(r => r.Status == ImportRowStatus.Skipped),
            ExpenseCount = toImport.Count(r => r.Type == ImportTransactionType.Expense),
            IncomeCount = toImport.Count(r => r.Type == ImportTransactionType.Income),
            ExpenseTotal = toImport.Where(r => r.Type == ImportTransactionType.Expense).Sum(r => r.Amount!.Value),
            IncomeTotal = toImport.Where(r => r.Type == ImportTransactionType.Income).Sum(r => r.Amount!.Value),
            FromDate = dated.Count == 0 ? null : dated.Min(),
            ToDate = dated.Count == 0 ? null : dated.Max()
        };
    }

    private static List<TransactionImportSheetDto> ToSheetDtos(ParsedImportFile file) => file.Sheets
        .Select(s => new TransactionImportSheetDto
        {
            Name = s.Name,
            Status = s.Status switch
            {
                ImportSheetStatus.Included => "included",
                ImportSheetStatus.Excluded => "excluded",
                ImportSheetStatus.NoTransactions => "noTransactions",
                _ => "unreadable"
            },
            RowCount = s.RowCount,
            Problem = s.Problem
        })
        .ToList();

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
        Category = analyzed.ExistingCategory?.Name ?? analyzed.NewCategoryName ?? analyzed.Row.Category,
        SourceCategory = analyzed.Row.Category is { } source
            && !string.Equals(
                TransactionImportAnalyzer.NormalizeName(source),
                TransactionImportAnalyzer.NormalizeName(analyzed.ExistingCategory?.Name ?? analyzed.NewCategoryName ?? source),
                StringComparison.Ordinal)
            && !string.Equals(TransactionImportAnalyzer.NormalizeName(source), analyzed.ExistingCategory?.Code, StringComparison.Ordinal)
                ? source
                : null,
        IsNewCategory = analyzed.Status is not ImportRowStatus.Invalid and not ImportRowStatus.Skipped
            && analyzed.Row.Type == ImportTransactionType.Expense
            && analyzed.ExistingCategory is null,
        IsOneShot = analyzed.Row.IsOneShot,
        IsCorrected = analyzed.Row.IsCorrected,
        SkipReason = analyzed.Row.SkipReason,
        Status = analyzed.Status switch
        {
            ImportRowStatus.Valid => "valid",
            ImportRowStatus.Invalid => "invalid",
            ImportRowStatus.AlreadyImported => "alreadyImported",
            ImportRowStatus.Skipped => "skipped",
            _ => "possibleDuplicate"
        },
        Errors = analyzed.Row.Errors
    };
}
