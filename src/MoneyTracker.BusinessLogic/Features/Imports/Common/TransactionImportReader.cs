using System.Globalization;
using ClosedXML.Excel;
using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Features.Imports.Common;

/// <summary>A spreadsheet row after parsing; <see cref="Errors"/> is empty when the row is valid.</summary>
internal sealed record ParsedImportRow(
    string Sheet,
    int RowNumber,
    ImportTransactionType? Type,
    DateOnly? Date,
    string? Description,
    decimal? Amount,
    string? Category,
    bool IsOneShot,
    IReadOnlyList<string> Errors)
{
    /// <summary>The values come from a correction made in the app, not from the file.</summary>
    public bool IsCorrected { get; init; }

    /// <summary>Left out (by the user, or automatically): neither imported nor blocking the import.</summary>
    public bool IsSkipped { get; init; }

    /// <summary>Why the row was left out automatically (no description, no amount); null when skipped by the user.</summary>
    public string? SkipReason { get; init; }

    public bool IsValid => Errors.Count == 0 && !IsSkipped;
}

public enum ImportSheetStatus
{
    /// <summary>Readable and selected: its rows are imported.</summary>
    Included,
    /// <summary>Readable but left out by the user (summaries with the same columns, projections...).</summary>
    Excluded,
    /// <summary>No recognised header: notes, statistics, charts. Never read.</summary>
    NoTransactions,
    /// <summary>Looks like a transactions sheet but cannot be read (missing columns, no month in the name).</summary>
    Unreadable
}

/// <summary>A non-empty worksheet of the workbook and how the import treats it.</summary>
internal sealed record ImportSheetSummary(string Name, ImportSheetStatus Status, int RowCount, string? Problem);

internal sealed record ParsedImportFile(
    IReadOnlyList<string> FileErrors,
    IReadOnlyList<ParsedImportRow> Rows,
    IReadOnlyList<ImportSheetSummary> Sheets)
{
    /// <summary>True when rows come from more than one worksheet (e.g. one sheet per month): messages then name the sheet.</summary>
    public bool IsMultiSheet => Sheets.Count(s => s.Status == ImportSheetStatus.Included) > 1;
}

/// <summary>
/// Reads an .xlsx workbook into <see cref="ParsedImportRow"/>s. Error messages use the current UI culture.
/// <para>
/// Every visible sheet is inspected (except the template's instructions/lists sheets) and reported in
/// <see cref="ParsedImportFile.Sheets"/>. Readable sheets are imported unless the caller passes a selection,
/// so a workbook with one tab per month works as is, while summaries or projections that share the same
/// columns can be left out. Sheets without a recognised header are never read.
/// </para>
/// </summary>
internal static class TransactionImportReader
{
    /// <summary>The header may sit below a title row: the first rows of each sheet are searched for it.</summary>
    private const int HeaderSearchRows = 10;

    private static readonly string[] DateFormats =
    [
        "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy"
    ];

    /// <param name="content">The .xlsx file.</param>
    /// <param name="selectedSheets">Sheets to import; null or empty imports every readable sheet.</param>
    public static ParsedImportFile Read(byte[] content, IReadOnlyCollection<string>? selectedSheets = null)
    {
        if (content.Length == 0)
            return FileError(Messages.Get("ImportFileEmpty"));

        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(new MemoryStream(content, writable: false));
        }
        catch (Exception)
        {
            return FileError(Messages.Get("ImportFileInvalid"));
        }

        var selection = selectedSheets is { Count: > 0 }
            ? new HashSet<string>(selectedSheets, StringComparer.Ordinal)
            : null;

        using (workbook)
        {
            var candidates = workbook.Worksheets
                .Where(ws => ws.Visibility == XLWorksheetVisibility.Visible
                    && !TransactionImportFormat.IgnoredSheetNames.Contains(TransactionImportFormat.Normalize(ws.Name)))
                .ToList();

            var culture = CultureInfo.CurrentUICulture;
            var rows = new List<ParsedImportRow>();
            var sheets = new List<ImportSheetSummary>();

            foreach (var worksheet in candidates)
            {
                if (worksheet.FirstRowUsed() is null)
                    continue;

                var (headerRow, columns) = FindHeader(worksheet);
                if (headerRow is null)
                {
                    sheets.Add(new ImportSheetSummary(worksheet.Name, ImportSheetStatus.NoTransactions, 0, null));
                    continue;
                }

                var missing = MissingColumns(columns);
                if (missing.Count > 0)
                {
                    var labels = string.Join(", ", missing.Select(c => TransactionImportFormat.HeaderLabel(c, culture)));
                    sheets.Add(new ImportSheetSummary(worksheet.Name, ImportSheetStatus.Unreadable, 0, Messages.Get("ImportMissingColumns", labels)));
                    continue;
                }

                // Day-of-month column without a full date column: month and year must come from the sheet name.
                (int Year, int Month)? sheetMonth = null;
                if (!columns.ContainsKey(ImportColumn.Date))
                {
                    sheetMonth = TransactionImportFormat.ParseSheetMonth(worksheet.Name);
                    if (sheetMonth is null)
                    {
                        sheets.Add(new ImportSheetSummary(worksheet.Name, ImportSheetStatus.Unreadable, 0, Messages.Get("ImportSheetMonthUnknown")));
                        continue;
                    }
                }

                var included = selection is null || selection.Contains(worksheet.Name);
                var layout = new SheetLayout(worksheet.Name, columns, sheetMonth);
                var sheetRows = 0;
                var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;
                for (var rowNumber = headerRow.Value + 1; rowNumber <= lastRow; rowNumber++)
                {
                    var cells = columns.ToDictionary(c => c.Key, c => worksheet.Cell(rowNumber, c.Value));
                    if (IsIgnorableRow(cells))
                        continue;

                    sheetRows++;
                    if (!included)
                        continue;

                    if (rows.Count == TransactionImportFormat.MaxRows)
                        return FileError(Messages.Get("ImportTooManyRows", TransactionImportFormat.MaxRows));

                    rows.Add(ParseRow(layout, rowNumber, cells));
                }

                sheets.Add(new ImportSheetSummary(
                    worksheet.Name,
                    included ? ImportSheetStatus.Included : ImportSheetStatus.Excluded,
                    sheetRows,
                    null));
            }

            if (rows.Count > 0)
                return new ParsedImportFile([], rows, sheets);

            return new ParsedImportFile([NothingToImportMessage(sheets, culture)], [], sheets);
        }
    }

    /// <summary>Explains why no row was read, so the user knows whether to fix the file or the selection.</summary>
    private static string NothingToImportMessage(IReadOnlyList<ImportSheetSummary> sheets, CultureInfo culture)
    {
        if (sheets.Any(s => s.Status == ImportSheetStatus.Excluded) && !sheets.Any(s => s.Status == ImportSheetStatus.Included))
            return Messages.Get("ImportNoSheetSelected");

        if (sheets.Any(s => s.Status is ImportSheetStatus.Included or ImportSheetStatus.Excluded))
            return Messages.Get("ImportNoRows");

        var unreadable = sheets.Where(s => s.Status == ImportSheetStatus.Unreadable).ToList();
        if (unreadable.Count == 1 && sheets.Count == 1)
            return unreadable[0].Problem!;
        if (unreadable.Count > 0)
            return Messages.Get("ImportNoReadableSheets");

        if (sheets.Count > 0)
        {
            var expected = string.Join(", ", TransactionImportFormat.RequiredColumns.Select(c => TransactionImportFormat.HeaderLabel(c, culture)));
            return Messages.Get("ImportMissingColumns", expected);
        }

        return Messages.Get("ImportNoRows");
    }

    /// <summary>
    /// Two layouts are accepted: Type + Amount, or separate Income/Expense amount columns.
    /// The date may be a full date or the day of the month (month and year from the sheet name).
    /// </summary>
    private static List<ImportColumn> MissingColumns(IReadOnlyDictionary<ImportColumn, int> columns)
    {
        var missing = new List<ImportColumn>();
        if (!columns.ContainsKey(ImportColumn.Date) && !columns.ContainsKey(ImportColumn.Day))
            missing.Add(ImportColumn.Date);
        if (!columns.ContainsKey(ImportColumn.Description))
            missing.Add(ImportColumn.Description);
        if (!HasSplitAmounts(columns))
        {
            if (!columns.ContainsKey(ImportColumn.Type)) missing.Add(ImportColumn.Type);
            if (!columns.ContainsKey(ImportColumn.Amount)) missing.Add(ImportColumn.Amount);
        }

        return missing;
    }

    private static bool HasSplitAmounts(IReadOnlyDictionary<ImportColumn, int> columns)
        => columns.ContainsKey(ImportColumn.IncomeAmount) || columns.ContainsKey(ImportColumn.ExpenseAmount);

    private static readonly HashSet<string> TotalLabels = new(StringComparer.Ordinal) { "totale", "totali", "total", "totals" };

    /// <summary>
    /// Skips rows with nothing but a date (ledgers often pre-fill the days of the month) and total rows
    /// without a date ("Totale" with the sums).
    /// </summary>
    private static bool IsIgnorableRow(IReadOnlyDictionary<ImportColumn, IXLCell> cells)
    {
        var content = cells.Where(c => c.Key is not ImportColumn.Date and not ImportColumn.Day).ToList();
        if (content.All(c => string.IsNullOrWhiteSpace(ReadText(c.Value))))
            return true;

        var dateCell = cells.TryGetValue(ImportColumn.Date, out var date) ? date : cells.GetValueOrDefault(ImportColumn.Day);
        var hasDate = dateCell is not null && !string.IsNullOrWhiteSpace(ReadText(dateCell));
        return !hasDate
            && cells.TryGetValue(ImportColumn.Description, out var description)
            && TotalLabels.Contains(TransactionImportFormat.Normalize(ReadText(description)));
    }

    private sealed record SheetLayout(string Name, IReadOnlyDictionary<ImportColumn, int> Columns, (int Year, int Month)? SheetMonth)
    {
        public bool SplitAmounts => HasSplitAmounts(Columns);
    }

    /// <summary>Returns the first row (among the first few used ones) containing at least two recognised headers.</summary>
    private static (int? HeaderRow, Dictionary<ImportColumn, int> Columns) FindHeader(IXLWorksheet worksheet)
    {
        var first = worksheet.FirstRowUsed()?.RowNumber();
        var last = worksheet.LastRowUsed()?.RowNumber();
        if (first is null || last is null)
            return (null, []);

        for (var rowNumber = first.Value; rowNumber <= Math.Min(last.Value, first.Value + HeaderSearchRows - 1); rowNumber++)
        {
            var columns = new Dictionary<ImportColumn, int>();
            foreach (var cell in worksheet.Row(rowNumber).CellsUsed())
            {
                if (TransactionImportFormat.ParseHeader(ReadText(cell)) is { } column)
                    columns.TryAdd(column, cell.Address.ColumnNumber);
            }

            if (columns.Count >= 2)
                return (rowNumber, columns);
        }

        return (null, []);
    }

    private static ParsedImportRow ParseRow(SheetLayout layout, int rowNumber, IReadOnlyDictionary<ImportColumn, IXLCell> cells)
    {
        var errors = new List<string>();

        ImportTransactionType? type;
        decimal? amount;
        if (layout.SplitAmounts)
        {
            (type, amount) = ParseSplitAmounts(cells, errors);
        }
        else
        {
            var typeText = ReadText(cells[ImportColumn.Type]);
            type = TransactionImportFormat.ParseType(typeText);
            if (type is null)
                errors.Add(string.IsNullOrWhiteSpace(typeText)
                    ? Messages.Get("ImportTypeRequired")
                    : Messages.Get("ImportTypeInvalid", typeText.Trim()));
            amount = null;
        }

        var date = cells.TryGetValue(ImportColumn.Date, out var dateCell)
            ? ParseDate(dateCell, errors, null)
            : ParseDate(cells[ImportColumn.Day], errors, layout.SheetMonth);

        var description = ReadText(cells[ImportColumn.Description]).Trim();
        if (description.Length == 0)
            errors.Add(Messages.Get("DescriptionRequired"));
        else if (description.Length > TransactionImportFormat.DescriptionMaxLength)
            errors.Add(Messages.Get("DescriptionTooLong"));

        if (!layout.SplitAmounts)
            amount = ParseAmount(cells[ImportColumn.Amount], errors);

        string? category = null;
        var isOneShot = false;
        if (type == ImportTransactionType.Expense)
        {
            category = cells.TryGetValue(ImportColumn.Category, out var categoryCell) ? ReadText(categoryCell).Trim() : string.Empty;
            if (category.Length == 0)
                errors.Add(Messages.Get("ImportCategoryRequired"));
            else if (category.Length > TransactionImportFormat.CategoryMaxLength)
                errors.Add(Messages.Get("CategoryNameTooLong"));

            if (cells.TryGetValue(ImportColumn.OneOff, out var oneOffCell))
                isOneShot = ParseOneOff(oneOffCell, errors);
        }

        var row = new ParsedImportRow(
            layout.Name,
            rowNumber,
            type,
            date,
            description.Length == 0 ? null : description,
            amount,
            string.IsNullOrEmpty(category) ? null : category,
            isOneShot,
            errors);

        // Rows without a description or without an amount (empty, 0 or "-") are notes or placeholders:
        // they are skipped instead of blocking the import. They can still be fixed in the app.
        var skipReason = description.Length == 0
            ? Messages.Get("ImportSkippedNoDescription")
            : !HasAmount(layout, cells) ? Messages.Get("ImportSkippedNoAmount") : null;

        return skipReason is null ? row : row with { Errors = [], IsSkipped = true, SkipReason = skipReason };
    }

    private static bool HasAmount(SheetLayout layout, IReadOnlyDictionary<ImportColumn, IXLCell> cells)
        => layout.SplitAmounts
            ? (cells.TryGetValue(ImportColumn.IncomeAmount, out var income) && IsFilledAmount(income))
                || (cells.TryGetValue(ImportColumn.ExpenseAmount, out var expense) && IsFilledAmount(expense))
            : IsFilledAmount(cells[ImportColumn.Amount]);

    /// <summary>
    /// Fills in the type and amount from whichever of "Entrata"/"Uscita" is filled; an empty cell,
    /// "0" or "-" counts as not filled.
    /// </summary>
    private static (ImportTransactionType? Type, decimal? Amount) ParseSplitAmounts(
        IReadOnlyDictionary<ImportColumn, IXLCell> cells,
        List<string> errors)
    {
        var income = cells.TryGetValue(ImportColumn.IncomeAmount, out var incomeCell) && IsFilledAmount(incomeCell) ? incomeCell : null;
        var expense = cells.TryGetValue(ImportColumn.ExpenseAmount, out var expenseCell) && IsFilledAmount(expenseCell) ? expenseCell : null;

        if (income is not null && expense is not null)
        {
            errors.Add(Messages.Get("ImportBothAmounts"));
            return (null, null);
        }

        if (income is null && expense is null)
        {
            errors.Add(Messages.Get("AmountRequired"));
            return (null, null);
        }

        return income is not null
            ? (ImportTransactionType.Income, ParseAmount(income, errors))
            : (ImportTransactionType.Expense, ParseAmount(expense!, errors));
    }

    private static bool IsFilledAmount(IXLCell cell)
    {
        var value = ReadValue(cell);
        if (value.IsNumber)
            return value.GetNumber() != 0;

        var text = ReadText(cell).Trim();
        return text.Length > 0 && text != "-" && ParseAmountText(text) is not 0m;
    }

    /// <param name="sheetMonth">Set when the cell holds the day of the month (monthly sheets).</param>
    private static DateOnly? ParseDate(IXLCell cell, List<string> errors, (int Year, int Month)? sheetMonth)
    {
        var value = ReadValue(cell);
        DateTime? parsed = null;

        if (sheetMonth is { } month && ReadDay(value) is { } day)
        {
            if (day > DateTime.DaysInMonth(month.Year, month.Month))
            {
                errors.Add(Messages.Get("ImportDayInvalid", day, new DateTime(month.Year, month.Month, 1).ToString("MMMM yyyy", CultureInfo.CurrentUICulture)));
                return null;
            }

            return new DateOnly(month.Year, month.Month, day);
        }

        // In a day-of-month column a plain number must be a day: 40 is a typo, not an Excel date in 1900.
        if (sheetMonth is not null && value.IsNumber)
        {
            errors.Add(Messages.Get("ImportDateInvalid", ReadText(cell).Trim()));
            return null;
        }

        if (value.IsDateTime)
            parsed = value.GetDateTime();
        else if (value.IsNumber && value.GetNumber() is var serial && serial is >= 1 and < 2958466)
            parsed = DateTime.FromOADate(serial);
        else if (value.IsText && DateTime.TryParseExact(
                     value.GetText().Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fromText))
            parsed = fromText;

        if (parsed is null)
        {
            var text = ReadText(cell);
            errors.Add(string.IsNullOrWhiteSpace(text)
                ? Messages.Get("DateRequired")
                : Messages.Get("ImportDateInvalid", text.Trim()));
            return null;
        }

        if (parsed.Value.Year is < TransactionImportFormat.MinYear or > TransactionImportFormat.MaxYear)
        {
            errors.Add(Messages.Get("ImportDateOutOfRange", TransactionImportFormat.MinYear, TransactionImportFormat.MaxYear));
            return null;
        }

        return DateOnly.FromDateTime(parsed.Value);
    }

    /// <summary>A whole number from 1 to 31, as number or text ("15", "15.0" is not accepted as text).</summary>
    private static int? ReadDay(XLCellValue value)
    {
        if (value.IsNumber && value.GetNumber() is var number && number is >= 1 and <= 31 && Math.Floor(number) == number)
            return (int)number;
        if (value.IsText && int.TryParse(value.GetText().Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var day) && day is >= 1 and <= 31)
            return day;
        return null;
    }

    private static decimal? ParseAmount(IXLCell cell, List<string> errors)
    {
        var value = ReadValue(cell);
        decimal? amount = null;

        if (value.IsNumber)
        {
            var number = value.GetNumber();
            if (Math.Abs(number) < 1e15)
                amount = Math.Round((decimal)number, 6);
        }
        else if (value.IsText)
        {
            amount = ParseAmountText(value.GetText());
        }

        if (amount is null)
        {
            var text = ReadText(cell);
            errors.Add(string.IsNullOrWhiteSpace(text)
                ? Messages.Get("AmountRequired")
                : Messages.Get("ImportAmountInvalid", text.Trim()));
            return null;
        }

        if (amount <= 0)
        {
            errors.Add(Messages.Get("AmountMustBePositive"));
            return null;
        }

        if (decimal.Round(amount.Value, 2) != amount.Value)
        {
            errors.Add(Messages.Get("AmountMaxTwoDecimals"));
            return null;
        }

        return amount;
    }

    /// <summary>
    /// Accepts "1234.56", "1234,56", "1.234,56", "1,234.56" and an optional currency symbol.
    /// When both separators appear, the last one is the decimal separator.
    /// </summary>
    internal static decimal? ParseAmountText(string text)
    {
        var cleaned = new string(text.Where(c => char.IsDigit(c) || c is ',' or '.' or '-').ToArray());
        if (cleaned.Length == 0 || cleaned.Count(c => c == '-') > 1 || (cleaned.Contains('-') && cleaned[0] != '-'))
            return null;

        var lastComma = cleaned.LastIndexOf(',');
        var lastDot = cleaned.LastIndexOf('.');
        char? decimalSeparator = (lastComma, lastDot) switch
        {
            (-1, -1) => null,
            (> -1, -1) => cleaned.Count(c => c == ',') == 1 ? ',' : null,
            (-1, > -1) => cleaned.Count(c => c == '.') == 1 ? '.' : null,
            _ => lastComma > lastDot ? ',' : '.'
        };

        var thousandsSeparator = decimalSeparator == ',' ? '.' : ',';
        if (decimalSeparator is null && (lastComma > -1 || lastDot > -1))
            thousandsSeparator = lastComma > -1 ? ',' : '.';

        var normalized = cleaned.Replace(thousandsSeparator.ToString(), string.Empty);
        if (decimalSeparator is { } separator)
            normalized = normalized.Replace(separator, '.');

        return decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    private static bool ParseOneOff(IXLCell cell, List<string> errors)
    {
        var value = ReadValue(cell);
        if (value.IsBoolean)
            return value.GetBoolean();

        var text = ReadText(cell);
        if (TransactionImportFormat.ParseBoolean(text) is { } parsed)
            return parsed;

        errors.Add(Messages.Get("ImportOneOffInvalid", text.Trim()));
        return false;
    }

    /// <summary>Formula cells are read from the value Excel cached when the file was saved.</summary>
    private static XLCellValue ReadValue(IXLCell cell)
        => cell.HasFormula ? cell.CachedValue : cell.Value;

    private static string ReadText(IXLCell cell)
    {
        var value = ReadValue(cell);
        if (value.IsBlank) return string.Empty;
        if (value.IsText) return value.GetText();
        return cell.GetFormattedString();
    }

    private static ParsedImportFile FileError(string message) => new([message], [], []);
}
