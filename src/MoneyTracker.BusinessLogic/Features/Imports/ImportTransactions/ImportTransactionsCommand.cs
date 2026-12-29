using MoneyTracker.BusinessLogic.Features.Imports.Common;

namespace MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;

/// <summary>
/// Imports every valid row of an .xlsx file in a single transaction.
/// The import is refused if the file has any invalid row; rows imported before are always skipped.
/// </summary>
/// <param name="Content">The .xlsx file.</param>
/// <param name="IncludePossibleDuplicates">Also import rows that match an existing transaction by type, date, amount and description.</param>
/// <param name="Sheets">Sheets to import; null or empty means every readable sheet.</param>
/// <param name="CategoryMappings">How to treat file categories without an exact match; unmapped ones are created as named in the file.</param>
/// <param name="RowCorrections">Rows fixed or skipped in the app, as in the preview.</param>
public sealed record ImportTransactionsCommand(
    byte[] Content,
    bool IncludePossibleDuplicates = false,
    IReadOnlyList<string>? Sheets = null,
    IReadOnlyList<CategoryMapping>? CategoryMappings = null,
    IReadOnlyList<RowCorrection>? RowCorrections = null);

public sealed class TransactionImportResultDto
{
    public int ImportedExpenses { get; init; }
    public int ImportedIncomes { get; init; }
    public int SkippedAlreadyImported { get; init; }
    public int SkippedPossibleDuplicates { get; init; }
    /// <summary>Rows left out: skipped in the preview, or without a description or an amount.</summary>
    public int SkippedByUser { get; init; }
    public IReadOnlyList<string> CreatedCategories { get; init; } = [];
}
