using MoneyTracker.BusinessLogic.Features.Imports.Common;

namespace MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;

/// <summary>
/// Parses an .xlsx file and reports what an import would do, without saving anything.
/// </summary>
/// <param name="Content">The .xlsx file.</param>
/// <param name="Sheets">Sheets to analyse; null or empty means every readable sheet.</param>
/// <param name="CategoryMappings">How to treat file categories without an exact match.</param>
/// <param name="RowCorrections">Rows fixed or skipped in the app.</param>
public sealed record PreviewTransactionImportQuery(
    byte[] Content,
    IReadOnlyList<string>? Sheets = null,
    IReadOnlyList<CategoryMapping>? CategoryMappings = null,
    IReadOnlyList<RowCorrection>? RowCorrections = null);

public sealed class TransactionImportPreviewDto
{
    /// <summary>Problems with the file as a whole (not an Excel file, missing columns...). When present, <see cref="Rows"/> is empty.</summary>
    public IReadOnlyList<string> FileErrors { get; init; } = [];
    public IReadOnlyList<TransactionImportRowDto> Rows { get; init; } = [];
    /// <summary>Categories that the import will create, after applying the mappings.</summary>
    public IReadOnlyList<string> NewCategories { get; init; } = [];
    /// <summary>File categories without an exact match, with a suggestion and the current choice.</summary>
    public IReadOnlyList<UnmatchedCategoryDto> UnmatchedCategories { get; init; } = [];
    /// <summary>Every non-empty worksheet in workbook order, with whether it is imported; also filled when <see cref="FileErrors"/> is.</summary>
    public IReadOnlyList<TransactionImportSheetDto> Sheets { get; init; } = [];
    public int TotalRows { get; init; }
    public int ValidCount { get; init; }
    public int InvalidCount { get; init; }
    public int AlreadyImportedCount { get; init; }
    public int PossibleDuplicateCount { get; init; }
    /// <summary>Rows left out, by the user or automatically (no description or no amount).</summary>
    public int SkippedCount { get; init; }
    public int ExpenseCount { get; init; }
    public int IncomeCount { get; init; }
    public decimal ExpenseTotal { get; init; }
    public decimal IncomeTotal { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
}

public sealed class UnmatchedCategoryDto
{
    /// <summary>Name as written in the file.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Expense rows using it.</summary>
    public int RowCount { get; init; }
    public Guid? SuggestedCategoryId { get; init; }
    public string? SuggestedCategoryName { get; init; }
    /// <summary>Existing category the rows go to, when mapped.</summary>
    public Guid? MappedCategoryId { get; init; }
    /// <summary>Category that will be created for the rows, when not mapped to an existing one.</summary>
    public string? NewCategoryName { get; init; }
}

public sealed class TransactionImportSheetDto
{
    public string Name { get; init; } = string.Empty;
    /// <summary>"included", "excluded", "noTransactions" or "unreadable".</summary>
    public string Status { get; init; } = string.Empty;
    /// <summary>Transaction rows found, also for excluded sheets.</summary>
    public int RowCount { get; init; }
    /// <summary>Why an unreadable sheet cannot be imported.</summary>
    public string? Problem { get; init; }
}

public sealed class TransactionImportRowDto
{
    /// <summary>Worksheet the row comes from.</summary>
    public string Sheet { get; init; } = string.Empty;
    public int RowNumber { get; init; }
    /// <summary>"expense" or "income"; null when the type is invalid.</summary>
    public string? Type { get; init; }
    public DateOnly? Date { get; init; }
    public string? Description { get; init; }
    public decimal? Amount { get; init; }
    /// <summary>Category the expense goes to (after mapping).</summary>
    public string? Category { get; init; }
    /// <summary>Category as written in the file, when the row was remapped to another name.</summary>
    public string? SourceCategory { get; init; }
    public bool IsNewCategory { get; init; }
    public bool IsOneShot { get; init; }
    /// <summary>The values come from a correction made in the app.</summary>
    public bool IsCorrected { get; init; }
    /// <summary>Why a skipped row was left out automatically; null when the user skipped it.</summary>
    public string? SkipReason { get; init; }
    /// <summary>"valid", "invalid", "alreadyImported", "possibleDuplicate" or "skipped".</summary>
    public string Status { get; init; } = string.Empty;
    public IReadOnlyList<string> Errors { get; init; } = [];
}
