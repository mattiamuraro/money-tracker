namespace MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;

/// <summary>
/// Imports every valid row of an .xlsx file in a single transaction.
/// The import is refused if the file has any invalid row; rows imported before are always skipped.
/// </summary>
/// <param name="Content">The .xlsx file.</param>
/// <param name="IncludePossibleDuplicates">Also import rows that match an existing transaction by type, date, amount and description.</param>
public sealed record ImportTransactionsCommand(byte[] Content, bool IncludePossibleDuplicates = false);

public sealed class TransactionImportResultDto
{
    public int ImportedExpenses { get; init; }
    public int ImportedIncomes { get; init; }
    public int SkippedAlreadyImported { get; init; }
    public int SkippedPossibleDuplicates { get; init; }
    public IReadOnlyList<string> CreatedCategories { get; init; } = [];
}
