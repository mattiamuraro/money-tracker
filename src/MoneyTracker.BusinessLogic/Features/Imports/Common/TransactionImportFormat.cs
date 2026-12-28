using System.Globalization;
using System.Text;

namespace MoneyTracker.BusinessLogic.Features.Imports.Common;

/// <summary>
/// Describes the spreadsheet layout accepted by the transaction import.
/// Headers and values are accepted in both English and Italian, regardless of the UI language.
/// </summary>
public static class TransactionImportFormat
{
    public const int MaxRows = 10_000;
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;
    public const string IdempotencyKeyPrefix = "import:";
    public const int DescriptionMaxLength = 100;
    public const int CategoryMaxLength = 50;
    public const int MinYear = 1900;
    public const int MaxYear = 2100;

    internal static readonly ImportColumn[] RequiredColumns =
        [ImportColumn.Date, ImportColumn.Type, ImportColumn.Description, ImportColumn.Amount];

    internal static readonly ImportColumn[] AllColumns =
        [ImportColumn.Date, ImportColumn.Type, ImportColumn.Description, ImportColumn.Amount, ImportColumn.Category, ImportColumn.OneOff];

    private static readonly Dictionary<string, ImportColumn> HeaderAliases = new(StringComparer.Ordinal)
    {
        ["data"] = ImportColumn.Date,
        ["date"] = ImportColumn.Date,
        ["tipo"] = ImportColumn.Type,
        ["type"] = ImportColumn.Type,
        ["descrizione"] = ImportColumn.Description,
        ["description"] = ImportColumn.Description,
        ["importo"] = ImportColumn.Amount,
        ["amount"] = ImportColumn.Amount,
        ["categoria"] = ImportColumn.Category,
        ["category"] = ImportColumn.Category,
        ["unatantum"] = ImportColumn.OneOff,
        ["oneoff"] = ImportColumn.OneOff,
        ["oneshot"] = ImportColumn.OneOff,
        ["mensileextra"] = ImportColumn.OneOff,
        ["extra"] = ImportColumn.OneOff,
        // Monthly ledger layout: "Causale", separate "Entrata"/"Uscita" amounts, day of the month in the first column.
        ["causale"] = ImportColumn.Description,
        ["entrata"] = ImportColumn.IncomeAmount,
        ["entrate"] = ImportColumn.IncomeAmount,
        ["income"] = ImportColumn.IncomeAmount,
        ["incomes"] = ImportColumn.IncomeAmount,
        ["uscita"] = ImportColumn.ExpenseAmount,
        ["uscite"] = ImportColumn.ExpenseAmount,
        ["expense"] = ImportColumn.ExpenseAmount,
        ["expenses"] = ImportColumn.ExpenseAmount,
        ["giorno"] = ImportColumn.Day,
        ["day"] = ImportColumn.Day,
    };

    /// <summary>Full and abbreviated month names (Italian and English), normalized.</summary>
    private static readonly Dictionary<string, int> MonthNames = BuildMonthNames();

    private static Dictionary<string, int> BuildMonthNames()
    {
        string[][] names =
        [
            ["gennaio", "gen", "january", "jan"],
            ["febbraio", "feb", "february"],
            ["marzo", "mar", "march"],
            ["aprile", "apr", "april"],
            ["maggio", "mag", "may"],
            ["giugno", "giu", "june", "jun"],
            ["luglio", "lug", "july", "jul"],
            ["agosto", "ago", "august", "aug"],
            ["settembre", "set", "september", "sep", "sept"],
            ["ottobre", "ott", "october", "oct"],
            ["novembre", "nov", "november"],
            ["dicembre", "dic", "december", "dec"],
        ];

        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var month = 0; month < names.Length; month++)
            foreach (var name in names[month])
                map[name] = month + 1;
        return map;
    }

    private static readonly HashSet<string> ExpenseValues = new(StringComparer.Ordinal) { "spesa", "uscita", "expense", "outflow" };
    private static readonly HashSet<string> IncomeValues = new(StringComparer.Ordinal) { "entrata", "income", "inflow" };
    private static readonly HashSet<string> TrueValues = new(StringComparer.Ordinal) { "si", "s", "yes", "y", "true", "vero", "1", "x", "extra" };
    private static readonly HashSet<string> FalseValues = new(StringComparer.Ordinal) { "", "no", "n", "false", "falso", "0", "mensile" };

    /// <summary>Service sheets of the template, never read as transactions.</summary>
    internal static readonly HashSet<string> IgnoredSheetNames = new(StringComparer.Ordinal) { "istruzioni", "instructions", "liste", "lists" };

    /// <summary>
    /// A full month name used as header ("Luglio") marks the day-of-month column: the month itself is
    /// taken from the sheet name, because monthly sheets are often copies with a stale header.
    /// </summary>
    internal static ImportColumn? ParseHeader(string? header)
    {
        var normalized = Normalize(header);
        if (HeaderAliases.TryGetValue(normalized, out var column))
            return column;
        return normalized.Length > 3 && MonthNames.ContainsKey(normalized) ? ImportColumn.Day : null;
    }

    /// <summary>Reads month and year from a sheet name such as "Luglio 2026", "Jul 2026" or "2026-07".</summary>
    internal static (int Year, int Month)? ParseSheetMonth(string? sheetName)
    {
        if (string.IsNullOrWhiteSpace(sheetName))
            return null;

        var tokens = System.Text.RegularExpressions.Regex.Split(sheetName.Trim(), @"[^\p{L}\p{N}]+")
            .Select(Normalize)
            .Where(t => t.Length > 0)
            .ToList();

        int? year = null;
        int? month = null;
        foreach (var token in tokens)
        {
            if (year is null && token.Length == 4 && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y is >= MinYear and <= MaxYear)
                year = y;
            else if (month is null && MonthNames.TryGetValue(token, out var m))
                month = m;
            else if (month is null && token.Length <= 2 && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 12)
                month = n;
        }

        return year is not null && month is not null ? (year.Value, month.Value) : null;
    }

    internal static ImportTransactionType? ParseType(string? value)
    {
        var normalized = Normalize(value);
        if (ExpenseValues.Contains(normalized)) return ImportTransactionType.Expense;
        if (IncomeValues.Contains(normalized)) return ImportTransactionType.Income;
        return null;
    }

    internal static bool? ParseBoolean(string? value)
    {
        // "*" marks the flag in hand-kept ledgers ("Mensile/extra" column).
        if (value?.Trim() == "*") return true;
        var normalized = Normalize(value);
        if (TrueValues.Contains(normalized)) return true;
        if (FalseValues.Contains(normalized)) return false;
        return null;
    }

    /// <summary>Lowercases, strips diacritics and keeps only letters and digits ("Una tantum" → "unatantum").</summary>
    internal static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    internal static bool IsItalian(CultureInfo culture)
        => string.Equals(culture.TwoLetterISOLanguageName, "it", StringComparison.OrdinalIgnoreCase);

    internal static string HeaderLabel(ImportColumn column, CultureInfo culture) => (column, IsItalian(culture)) switch
    {
        (ImportColumn.Date, true) => "Data",
        (ImportColumn.Type, true) => "Tipo",
        (ImportColumn.Description, true) => "Descrizione",
        (ImportColumn.Amount, true) => "Importo",
        (ImportColumn.Category, true) => "Categoria",
        (ImportColumn.OneOff, true) => "Una tantum",
        (ImportColumn.Date, false) => "Date",
        (ImportColumn.Type, false) => "Type",
        (ImportColumn.Description, false) => "Description",
        (ImportColumn.Amount, false) => "Amount",
        (ImportColumn.Category, false) => "Category",
        (ImportColumn.OneOff, false) => "One-off",
        (ImportColumn.IncomeAmount, true) => "Entrata",
        (ImportColumn.ExpenseAmount, true) => "Uscita",
        (ImportColumn.Day, true) => "Giorno",
        (ImportColumn.IncomeAmount, false) => "Income",
        (ImportColumn.ExpenseAmount, false) => "Expense",
        (ImportColumn.Day, false) => "Day",
        _ => column.ToString()
    };

    internal static string TypeLabel(ImportTransactionType type, CultureInfo culture) => (type, IsItalian(culture)) switch
    {
        (ImportTransactionType.Expense, true) => "Spesa",
        (ImportTransactionType.Income, true) => "Entrata",
        (ImportTransactionType.Expense, false) => "Expense",
        _ => "Income"
    };

    internal static string BooleanLabel(bool value, CultureInfo culture) => (value, IsItalian(culture)) switch
    {
        (true, true) => "Sì",
        (false, true) => "No",
        (true, false) => "Yes",
        _ => "No"
    };
}

internal enum ImportColumn
{
    Date,
    Type,
    Description,
    Amount,
    Category,
    OneOff,
    /// <summary>Income amount in the two-amount layout ("Entrata"); the type follows from which amount is filled.</summary>
    IncomeAmount,
    /// <summary>Expense amount in the two-amount layout ("Uscita").</summary>
    ExpenseAmount,
    /// <summary>Day of the month; month and year come from the sheet name.</summary>
    Day
}

public enum ImportTransactionType
{
    Expense,
    Income
}
