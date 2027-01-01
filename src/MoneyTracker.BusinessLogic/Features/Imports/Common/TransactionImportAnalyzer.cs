using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Localization;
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
    PossibleDuplicate,
    /// <summary>Left out by the user in the preview: not imported, does not block the import.</summary>
    Skipped
}

/// <summary>
/// What to do with an expense category of the file that has no exact match:
/// link it to an existing category, or create a new one with another name.
/// Without a mapping, a category with the file's name is created.
/// </summary>
/// <param name="Source">Category name as written in the file (matched case-insensitively).</param>
/// <param name="CategoryId">Existing category to use.</param>
/// <param name="NewCategoryName">Name of the category to create (or of an existing one, which is then reused).</param>
public sealed record CategoryMapping(string Source, Guid? CategoryId, string? NewCategoryName);

/// <param name="ExistingCategory">Category the expense goes to, when it already exists.</param>
/// <param name="NewCategoryName">Category to create for the expense, when it does not.</param>
internal sealed record AnalyzedImportRow(
    ParsedImportRow Row,
    ImportRowStatus Status,
    string? IdempotencyKey,
    PaymentCategory? ExistingCategory,
    string? NewCategoryName = null);

/// <summary>A category name of the file without an exact match among the existing categories.</summary>
/// <param name="Suggestion">Existing category with a similar name, if any.</param>
/// <param name="MappedTo">Existing category chosen by the user.</param>
/// <param name="NewCategoryName">Category that will be created for these rows (the file name unless remapped).</param>
internal sealed record UnmatchedCategory(
    string Name,
    int RowCount,
    PaymentCategory? Suggestion,
    PaymentCategory? MappedTo,
    string? NewCategoryName);

internal sealed record TransactionImportAnalysis(
    ParsedImportFile File,
    IReadOnlyList<string> FileErrors,
    IReadOnlyList<AnalyzedImportRow> Rows,
    IReadOnlyList<string> NewCategories,
    IReadOnlyList<PaymentCategory> Categories,
    IReadOnlyList<UnmatchedCategory> UnmatchedCategories);

/// <summary>
/// Compares parsed rows with the database: resolves categories, detects rows imported before
/// and transactions that look like duplicates of existing ones.
/// </summary>
internal static class TransactionImportAnalyzer
{
    public static async Task<TransactionImportAnalysis> AnalyzeAsync(
        MoneyTrackerDbContext dbContext,
        ParsedImportFile file,
        IReadOnlyCollection<CategoryMapping>? categoryMappings,
        CancellationToken cancellationToken)
    {
        if (file.FileErrors.Count > 0)
            return new TransactionImportAnalysis(file, file.FileErrors, [], [], [], []);

        var categories = await dbContext.PaymentCategories.ToListAsync(cancellationToken);

        var (mappings, mappingErrors) = ValidateMappings(categoryMappings, categories);
        if (mappingErrors.Count > 0)
            return new TransactionImportAnalysis(file, mappingErrors, [], [], categories, []);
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
            if (row.IsSkipped)
            {
                analyzed.Add(new AnalyzedImportRow(row, ImportRowStatus.Skipped, null, null));
                continue;
            }

            if (!row.IsValid)
            {
                analyzed.Add(new AnalyzedImportRow(row, ImportRowStatus.Invalid, null, null));
                continue;
            }

            var key = keys[index]!;
            var (category, newCategoryName) = row.Type == ImportTransactionType.Expense
                ? ResolveCategory(categories, mappings, row.Category!)
                : (null, null);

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

            if (status != ImportRowStatus.AlreadyImported && newCategoryName is not null)
                newCategories.TryAdd(NormalizeName(newCategoryName), newCategoryName);

            analyzed.Add(new AnalyzedImportRow(row, status, key, category, newCategoryName));
        }

        return new TransactionImportAnalysis(
            file,
            [],
            analyzed,
            newCategories.Values.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList(),
            categories,
            FindUnmatched(analyzed, categories));
    }

    /// <summary>Keys mappings by normalized source name and checks their targets.</summary>
    private static (Dictionary<string, CategoryMapping> Mappings, List<string> Errors) ValidateMappings(
        IReadOnlyCollection<CategoryMapping>? categoryMappings,
        IReadOnlyCollection<PaymentCategory> categories)
    {
        var mappings = new Dictionary<string, CategoryMapping>(StringComparer.Ordinal);
        var errors = new List<string>();

        foreach (var mapping in categoryMappings ?? [])
        {
            if (string.IsNullOrWhiteSpace(mapping.Source))
                continue;

            if (mapping.CategoryId is { } id)
            {
                if (categories.All(c => c.Id != id))
                {
                    errors.Add(Messages.Get("ImportMappedCategoryNotFound", mapping.Source.Trim()));
                    continue;
                }
            }
            else if (mapping.NewCategoryName is not null)
            {
                var name = mapping.NewCategoryName.Trim();
                if (name.Length == 0)
                {
                    errors.Add(Messages.Get("ImportNewCategoryNameRequired", mapping.Source.Trim()));
                    continue;
                }

                if (name.Length > TransactionImportFormat.CategoryMaxLength)
                {
                    errors.Add(Messages.Get("ImportNewCategoryNameTooLong", mapping.Source.Trim()));
                    continue;
                }
            }
            else
            {
                continue;
            }

            mappings[NormalizeName(mapping.Source)] = mapping;
        }

        return (mappings, errors);
    }

    /// <summary>
    /// The user's mapping wins; otherwise an exact match (name or code); otherwise a new category named as in the file.
    /// </summary>
    private static (PaymentCategory? Existing, string? NewName) ResolveCategory(
        IReadOnlyCollection<PaymentCategory> categories,
        IReadOnlyDictionary<string, CategoryMapping> mappings,
        string source)
    {
        if (mappings.TryGetValue(NormalizeName(source), out var mapping))
        {
            if (mapping.CategoryId is { } id)
                return (categories.First(c => c.Id == id), null);

            var name = mapping.NewCategoryName!.Trim();
            return FindCategory(categories, name) is { } byName ? (byName, null) : (null, name);
        }

        return FindCategory(categories, source) is { } exact ? (exact, null) : (null, source.Trim());
    }

    private static List<UnmatchedCategory> FindUnmatched(
        IReadOnlyList<AnalyzedImportRow> rows,
        IReadOnlyCollection<PaymentCategory> categories)
    {
        return rows
            .Where(r => r.Status is ImportRowStatus.Valid or ImportRowStatus.PossibleDuplicate
                && r.Row.Type == ImportTransactionType.Expense
                && FindCategory(categories, r.Row.Category!) is null)
            .GroupBy(r => NormalizeName(r.Row.Category!))
            .Select(g =>
            {
                var first = g.First();
                return new UnmatchedCategory(
                    first.Row.Category!.Trim(),
                    g.Count(),
                    SuggestCategory(categories, first.Row.Category!),
                    first.ExistingCategory,
                    first.NewCategoryName);
            })
            .OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Finds an existing category with a similar name: same letters ignoring accents, spaces and punctuation,
    /// singular/plural ("Bolletta"/"Bollette"), one name containing the other, or a small typo.
    /// </summary>
    internal static PaymentCategory? SuggestCategory(IEnumerable<PaymentCategory> categories, string source)
    {
        var target = TransactionImportFormat.Normalize(source);
        if (target.Length == 0)
            return null;

        PaymentCategory? best = null;
        var bestScore = int.MaxValue;
        foreach (var category in categories)
        {
            var name = TransactionImportFormat.Normalize(category.Name);
            if (name.Length == 0)
                continue;

            int score;
            if (name == target)
                score = 0;
            else if (name.Length > 3 && target.Length > 3 && name[..^1] == target[..^1])
                score = 1;
            else if (Math.Min(name.Length, target.Length) >= 4
                && (name.Contains(Stem(target), StringComparison.Ordinal) || target.Contains(Stem(name), StringComparison.Ordinal)))
                score = 2 + Math.Abs(name.Length - target.Length);
            else if (Math.Min(name.Length, target.Length) >= 5 && Levenshtein(name, target) is var distance && distance <= 2)
                score = 10 + distance;
            else
                continue;

            if (score < bestScore)
            {
                bestScore = score;
                best = category;
            }
        }

        return best;
    }

    /// <summary>Drops a final vowel so that singular and plural match ("ristorante" → "ristorant").</summary>
    private static string Stem(string word)
        => word.Length > 4 && "aeiou".Contains(word[^1]) ? word[..^1] : word;

    private static int Levenshtein(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    internal static string NormalizeName(string name) => name.Trim().ToUpperInvariant();

    /// <summary>
    /// A perfect match, which needs no confirmation: same name or code ignoring case, or the same
    /// letters and digits ignoring accents, spaces and punctuation ("spesa-alimentare" = "Spesa alimentare").
    /// </summary>
    internal static PaymentCategory? FindCategory(IEnumerable<PaymentCategory> categories, string name)
    {
        var normalized = NormalizeName(name);
        var list = categories as IReadOnlyCollection<PaymentCategory> ?? categories.ToList();
        var letters = TransactionImportFormat.Normalize(name);
        return list.FirstOrDefault(c => c.NameNormalized == normalized)
            ?? list.FirstOrDefault(c => string.Equals(c.Code, normalized, StringComparison.Ordinal))
            ?? (letters.Length == 0 ? null : list.FirstOrDefault(c => TransactionImportFormat.Normalize(c.Name) == letters));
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
