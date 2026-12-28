namespace MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;

/// <summary>
/// Parses an .xlsx file and reports what an import would do, without saving anything.
/// </summary>
public sealed record PreviewTransactionImportQuery(byte[] Content);

public sealed class TransactionImportPreviewDto
{
    /// <summary>Problems with the file as a whole (not an Excel file, missing columns...). When present, <see cref="Rows"/> is empty.</summary>
    public IReadOnlyList<string> FileErrors { get; init; } = [];
    public IReadOnlyList<TransactionImportRowDto> Rows { get; init; } = [];
    public IReadOnlyList<string> NewCategories { get; init; } = [];
    /// <summary>Worksheets read, in workbook order (one per month in a monthly workbook).</summary>
    public IReadOnlyList<TransactionImportSheetDto> Sheets { get; init; } = [];
    /// <summary>Non-empty worksheets ignored because they have no transaction columns (notes, summaries...).</summary>
    public IReadOnlyList<string> SkippedSheets { get; init; } = [];
    public int TotalRows { get; init; }
    public int ValidCount { get; init; }
    public int InvalidCount { get; init; }
    public int AlreadyImportedCount { get; init; }
    public int PossibleDuplicateCount { get; init; }
    public int ExpenseCount { get; init; }
    public int IncomeCount { get; init; }
    public decimal ExpenseTotal { get; init; }
    public decimal IncomeTotal { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
}

public sealed class TransactionImportSheetDto
{
    public string Name { get; init; } = string.Empty;
    public int RowCount { get; init; }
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
    public string? Category { get; init; }
    public bool IsNewCategory { get; init; }
    public bool IsOneShot { get; init; }
    /// <summary>"valid", "invalid", "alreadyImported" or "possibleDuplicate".</summary>
    public string Status { get; init; } = string.Empty;
    public IReadOnlyList<string> Errors { get; init; } = [];
}
