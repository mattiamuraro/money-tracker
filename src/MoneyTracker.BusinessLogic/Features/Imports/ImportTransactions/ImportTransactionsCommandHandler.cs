using System.Text;
using FluentValidation;
using FluentValidation.Results;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Common.Localization;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;

public sealed class ImportTransactionsCommandHandler(MoneyTrackerDbContext dbContext)
    : IHandler<ImportTransactionsCommand, TransactionImportResultDto>
{
    private const int MaxReportedRowErrors = 10;
    private const int CategoryCodeMaxLength = 5;

    public async Task<TransactionImportResultDto> Handle(ImportTransactionsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var file = RowCorrections.Apply(TransactionImportReader.Read(command.Content, command.Sheets), command.RowCorrections);
        var analysis = await TransactionImportAnalyzer.AnalyzeAsync(dbContext, file, command.CategoryMappings, cancellationToken);

        EnsureImportable(analysis);

        var toImport = analysis.Rows
            .Where(r => r.Status == ImportRowStatus.Valid
                || (command.IncludePossibleDuplicates && r.Status == ImportRowStatus.PossibleDuplicate))
            .ToList();

        var createdCategories = CreateMissingCategories(toImport, analysis.Categories);

        foreach (var analyzed in toImport)
        {
            var row = analyzed.Row;
            var description = row.Description!;
            var date = row.Date!.Value.ToDateTime(TimeOnly.MinValue);

            if (row.Type == ImportTransactionType.Income)
            {
                dbContext.Incomes.Add(new Income
                {
                    Id = Guid.CreateVersion7(),
                    Description = description,
                    DescriptionNormalized = description.ToUpperInvariant(),
                    Amount = row.Amount!.Value,
                    Date = date,
                    IdempotencyKey = analyzed.IdempotencyKey
                });
            }
            else
            {
                var category = analyzed.ExistingCategory
                    ?? createdCategories[TransactionImportAnalyzer.NormalizeName(analyzed.NewCategoryName!)];

                dbContext.Payments.Add(new Payment
                {
                    Id = Guid.CreateVersion7(),
                    Description = description,
                    DescriptionNormalized = description.ToUpperInvariant(),
                    PaymentCategoryId = category.Id,
                    Amount = row.Amount!.Value,
                    Date = date,
                    IsOneShot = row.IsOneShot,
                    IdempotencyKey = analyzed.IdempotencyKey
                });
            }
        }

        // A single SaveChanges is atomic: either every row is stored or none is.
        await dbContext.SaveChangesAsync(cancellationToken);

        return new TransactionImportResultDto
        {
            ImportedExpenses = toImport.Count(r => r.Row.Type == ImportTransactionType.Expense),
            ImportedIncomes = toImport.Count(r => r.Row.Type == ImportTransactionType.Income),
            SkippedAlreadyImported = analysis.Rows.Count(r => r.Status == ImportRowStatus.AlreadyImported),
            SkippedPossibleDuplicates = command.IncludePossibleDuplicates
                ? 0
                : analysis.Rows.Count(r => r.Status == ImportRowStatus.PossibleDuplicate),
            SkippedByUser = analysis.Rows.Count(r => r.Status == ImportRowStatus.Skipped),
            CreatedCategories = createdCategories.Values.Select(c => c.Name).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList()
        };
    }

    private static void EnsureImportable(TransactionImportAnalysis analysis)
    {
        if (analysis.FileErrors.Count > 0)
            throw new ValidationException(analysis.FileErrors.Select(e => new ValidationFailure("file", e)));

        var invalid = analysis.Rows.Where(r => r.Status == ImportRowStatus.Invalid).ToList();
        if (invalid.Count == 0)
            return;

        var failures = new List<ValidationFailure>
        {
            new("file", Messages.Get("ImportHasInvalidRows", invalid.Count))
        };
        failures.AddRange(invalid
            .Take(MaxReportedRowErrors)
            .Select(r => new ValidationFailure("file", analysis.File.IsMultiSheet
                ? Messages.Get("ImportSheetRowError", r.Row.Sheet, r.Row.RowNumber, string.Join(" ", r.Row.Errors))
                : Messages.Get("ImportRowError", r.Row.RowNumber, string.Join(" ", r.Row.Errors)))));

        throw new ValidationException(failures);
    }

    private Dictionary<string, PaymentCategory> CreateMissingCategories(
        IEnumerable<AnalyzedImportRow> rows,
        IReadOnlyList<PaymentCategory> existingCategories)
    {
        var created = new Dictionary<string, PaymentCategory>(StringComparer.Ordinal);
        var usedCodes = existingCategories.Select(c => c.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows.Where(r => r.Row.Type == ImportTransactionType.Expense && r.ExistingCategory is null))
        {
            var name = row.NewCategoryName!;
            var normalized = TransactionImportAnalyzer.NormalizeName(name);
            if (created.ContainsKey(normalized))
                continue;

            var code = GenerateUniqueCode(name, usedCodes);
            usedCodes.Add(code);

            var category = new PaymentCategory
            {
                Id = Guid.CreateVersion7(),
                Name = name,
                NameNormalized = normalized,
                Code = code
            };

            dbContext.PaymentCategories.Add(category);
            created[normalized] = category;
        }

        return created;
    }

    /// <summary>Builds a code from the name ("Bollette casa" → "BOLLE") and adds a number on clashes ("BOLL2").</summary>
    internal static string GenerateUniqueCode(string name, ISet<string> usedCodes)
    {
        var letters = new StringBuilder();
        foreach (var c in TransactionImportFormat.Normalize(name).ToUpperInvariant())
        {
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
                letters.Append(c);
        }

        var baseCode = letters.Length == 0 ? "CAT" : letters.ToString();
        var candidate = baseCode[..Math.Min(CategoryCodeMaxLength, baseCode.Length)];
        if (!usedCodes.Contains(candidate))
            return candidate;

        for (var suffix = 2; ; suffix++)
        {
            var suffixText = suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var prefix = baseCode[..Math.Min(CategoryCodeMaxLength - suffixText.Length, baseCode.Length)];
            candidate = prefix + suffixText;
            if (!usedCodes.Contains(candidate))
                return candidate;
        }
    }
}
