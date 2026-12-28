using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Imports.Common;

public enum ImportRowStatus
{
    /// <summary>The row will be imported.</summary>
    Valid,
    /// <summary>The row has errors; the import is blocked until they are fixed.</summary>
    Invalid,
    /// <summary>The same row was already imported (also when it was deleted later); it is always skipped.</summary>
    AlreadyImported,
    /// <summary>A transaction with the same type, date, amount and description already exists; skipped unless requested.</summary>
    PossibleDuplicate
}

internal sealed record AnalyzedImportRow(
    ParsedImportRow Row,
    ImportRowStatus Status,
    string? IdempotencyKey,
    PaymentCategory? ExistingCategory);

internal sealed record TransactionImportAnalysis(
    ParsedImportFile File,
    IReadOnlyList<string> FileErrors,
    IReadOnlyList<AnalyzedImportRow> Rows,
    IReadOnlyList<string> NewCategories,
    IReadOnlyList<PaymentCategory> Categories);

/// <summary>
/// Compares parsed rows with the database: resolves categories, detects rows imported before
/// and transactions that look like duplicates of existing ones.
/// </summary>
internal static class TransactionImportAnalyzer
{
    public static async Task<TransactionImportAnalysis> AnalyzeAsync(
        MoneyTrackerDbContext dbContext,
        ParsedImportFile file,
        CancellationToken cancellationToken)
    {
        if (file.FileErrors.Count > 0)
            return new TransactionImportAnalysis(file, file.FileErrors, [], [], []);

        var categories = await dbContext.PaymentCategories.ToListAsync(cancellationToken);
        var keys = ComputeIdempotencyKeys(file.Rows);

        var validRows = file.Rows.Where(r => r.IsValid).ToList();
        var existing = validRows.Count == 0
            ? []
            : await LoadExistingAsync(dbContext, validRows.Min(r => r.Date!.Value), validRows.Max(r => r.Date!.Value), cancellationToken);

        var existingKeys = existing.Where(e => e.IdempotencyKey != null).Select(e => e.IdempotencyKey!).ToHashSet(StringComparer.Ordinal);
        var fileKeys = keys.OfType<string>().ToHashSet(StringComparer.Ordinal);

        // Live transactions not created by this very file: each one can "absorb" one matching row.
        var duplicateBudget = existing
            .Where(e => !e.IsDeleted && (e.IdempotencyKey is null || !fileKeys.Contains(e.IdempotencyKey)))
            .GroupBy(e => e.Signature)
            .ToDictionary(g => g.Key, g => g.Count());

        var analyzed = new List<AnalyzedImportRow>(file.Rows.Count);
        var newCategories = new Dictionary<string, string>(StringComparer.Ordinal);

        for (var index = 0; index < file.Rows.Count; index++)
        {
            var row = file.Rows[index];
            if (!row.IsValid)
            {
                analyzed.Add(new AnalyzedImportRow(row, ImportRowStatus.Invalid, null, null));
                continue;
            }

            var key = keys[index]!;
            var category = row.Type == ImportTransactionType.Expense ? FindCategory(categories, row.Category!) : null;

            ImportRowStatus status;
            if (existingKeys.Contains(key))
            {
                status = ImportRowStatus.AlreadyImported;
            }
            else if (duplicateBudget.TryGetValue(Signature(row), out var remaining) && remaining > 0)
            {
                duplicateBudget[Signature(row)] = remaining - 1;
                status = ImportRowStatus.PossibleDuplicate;
            }
            else
            {
                status = ImportRowStatus.Valid;
            }

            if (status != ImportRowStatus.AlreadyImported && row.Type == ImportTransactionType.Expense && category is null)
                newCategories.TryAdd(NormalizeName(row.Category!), row.Category!);

            analyzed.Add(new AnalyzedImportRow(row, status, key, category));
        }

        return new TransactionImportAnalysis(file, [], analyzed, newCategories.Values.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList(), categories);
    }

    internal static string NormalizeName(string name) => name.Trim().ToUpperInvariant();

    internal static PaymentCategory? FindCategory(IEnumerable<PaymentCategory> categories, string name)
    {
        var normalized = NormalizeName(name);
        var list = categories as IReadOnlyCollection<PaymentCategory> ?? categories.ToList();
        return list.FirstOrDefault(c => c.NameNormalized == normalized)
            ?? list.FirstOrDefault(c => string.Equals(c.Code, normalized, StringComparison.Ordinal));
    }

    /// <summary>
    /// Key = hash of the row content plus its ordinal among identical rows of the same file,
    /// so two identical coffees on the same day stay two transactions and re-importing the file is a no-op.
    /// </summary>
    /// <remarks>The sheet is not part of the key: moving a row to another tab does not make it new.</remarks>
    private static string?[] ComputeIdempotencyKeys(IReadOnlyList<ParsedImportRow> rows)
    {
        var keys = new string?[rows.Count];
        var ordinals = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (!row.IsValid)
                continue;

            var content = string.Join('|',
                row.Type == ImportTransactionType.Income ? "I" : "E",
                row.Date!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                NormalizeName(row.Description!),
                row.Amount!.Value.ToString("0.00", CultureInfo.InvariantCulture),
                row.Category is null ? string.Empty : NormalizeName(row.Category),
                row.IsOneShot ? "1" : "0");

            var ordinal = ordinals.TryGetValue(content, out var seen) ? seen + 1 : 0;
            ordinals[content] = ordinal;

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{content}|{ordinal}"));
            keys[index] = TransactionImportFormat.IdempotencyKeyPrefix + Convert.ToHexStringLower(hash);
        }

        return keys;
    }

    private static string Signature(ParsedImportRow row)
        => Signature(row.Type == ImportTransactionType.Income, row.Date!.Value, row.Amount!.Value, NormalizeName(row.Description!));

    private static string Signature(bool isIncome, DateOnly date, decimal amount, string descriptionNormalized)
        => string.Join('|',
            isIncome ? "I" : "E",
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            amount.ToString("0.00", CultureInfo.InvariantCulture),
            descriptionNormalized);

    private static async Task<List<ExistingTransaction>> LoadExistingAsync(
        MoneyTrackerDbContext dbContext,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var payments = await dbContext.Payments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.Date >= start && p.Date < end)
            .Select(p => new { p.Date, p.Amount, p.DescriptionNormalized, p.IdempotencyKey, p.IsDeleted })
            .ToListAsync(cancellationToken);

        var incomes = await dbContext.Incomes
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => i.Date >= start && i.Date < end)
            .Select(i => new { i.Date, i.Amount, i.DescriptionNormalized, i.IdempotencyKey, i.IsDeleted })
            .ToListAsync(cancellationToken);

        return payments
            .Select(p => new ExistingTransaction(
                Signature(false, DateOnly.FromDateTime(p.Date), p.Amount, p.DescriptionNormalized), p.IdempotencyKey, p.IsDeleted))
            .Concat(incomes.Select(i => new ExistingTransaction(
                Signature(true, DateOnly.FromDateTime(i.Date), i.Amount, i.DescriptionNormalized), i.IdempotencyKey, i.IsDeleted)))
            .ToList();
    }

    private sealed record ExistingTransaction(string Signature, string? IdempotencyKey, bool IsDeleted);
}
