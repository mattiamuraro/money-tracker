using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Imports.Common;

/// <summary>
/// Values typed in the app for one row of the file, replacing what was read from it,
/// so that errors can be fixed without editing the workbook and uploading it again.
/// </summary>
/// <param name="Sheet">Worksheet of the row.</param>
/// <param name="RowNumber">Excel row number.</param>
/// <param name="Skip">Leave the row out: it is neither imported nor blocks the import.</param>
/// <param name="Type">"expense" or "income" (the file's words are accepted too).</param>
/// <param name="Category">Category name or code, for expenses; then resolved and mapped like a file category.</param>
public sealed record RowCorrection(
    string Sheet,
    int RowNumber,
    bool Skip = false,
    string? Type = null,
    DateOnly? Date = null,
    string? Description = null,
    decimal? Amount = null,
    string? Category = null,
    bool IsOneShot = false);

internal static class RowCorrections
{
    /// <summary>
    /// Replaces the corrected rows with the typed values, validated with the same rules as the file.
    /// Corrections for rows that are not in the file (or in a sheet not selected) are ignored.
    /// </summary>
    public static ParsedImportFile Apply(ParsedImportFile file, IReadOnlyCollection<RowCorrection>? corrections)
    {
        if (corrections is null || corrections.Count == 0 || file.Rows.Count == 0)
            return file;

        var byRow = new Dictionary<(string Sheet, int Row), RowCorrection>();
        foreach (var correction in corrections)
        {
            if (correction?.Sheet is not null)
                byRow[(correction.Sheet, correction.RowNumber)] = correction;
        }

        var rows = file.Rows
            .Select(row => byRow.TryGetValue((row.Sheet, row.RowNumber), out var correction) ? Correct(row, correction) : row)
            .ToList();

        return file with { Rows = rows };
    }

    private static ParsedImportRow Correct(ParsedImportRow original, RowCorrection correction)
    {
        if (correction.Skip)
            return original with { IsSkipped = true, IsCorrected = false, SkipReason = null, Errors = [] };

        var errors = new List<string>();

        var type = TransactionImportFormat.ParseType(correction.Type);
        if (type is null)
            errors.Add(string.IsNullOrWhiteSpace(correction.Type)
                ? Messages.Get("ImportTypeRequired")
                : Messages.Get("ImportTypeInvalid", correction.Type.Trim()));

        var date = correction.Date;
        if (date is null)
        {
            errors.Add(Messages.Get("DateRequired"));
        }
        else if (date.Value.Year is < TransactionImportFormat.MinYear or > TransactionImportFormat.MaxYear)
        {
            errors.Add(Messages.Get("ImportDateOutOfRange", TransactionImportFormat.MinYear, TransactionImportFormat.MaxYear));
            date = null;
        }

        var description = correction.Description?.Trim() ?? string.Empty;
        if (description.Length == 0)
            errors.Add(Messages.Get("DescriptionRequired"));
        else if (description.Length > TransactionImportFormat.DescriptionMaxLength)
            errors.Add(Messages.Get("DescriptionTooLong"));

        var amount = correction.Amount;
        if (amount is null)
        {
            errors.Add(Messages.Get("AmountRequired"));
        }
        else if (amount <= 0)
        {
            errors.Add(Messages.Get("AmountMustBePositive"));
            amount = null;
        }
        else if (decimal.Round(amount.Value, 2) != amount.Value)
        {
            errors.Add(Messages.Get("AmountMaxTwoDecimals"));
            amount = null;
        }

        string? category = null;
        if (type == ImportTransactionType.Expense)
        {
            category = correction.Category?.Trim() ?? string.Empty;
            if (category.Length == 0)
                errors.Add(Messages.Get("ImportCategoryRequired"));
            else if (category.Length > TransactionImportFormat.CategoryMaxLength)
                errors.Add(Messages.Get("CategoryNameTooLong"));
        }

        return new ParsedImportRow(
            original.Sheet,
            original.RowNumber,
            type,
            date,
            description.Length == 0 ? null : description,
            amount,
            string.IsNullOrEmpty(category) ? null : category,
            type == ImportTransactionType.Expense && correction.IsOneShot,
            errors)
        {
            IsCorrected = true
        };
    }
}
