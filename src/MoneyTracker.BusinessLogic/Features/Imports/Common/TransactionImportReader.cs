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
    public bool IsValid => Errors.Count == 0;
}

/// <summary>A worksheet that contributed rows to the import.</summary>
internal sealed record ImportSheetSummary(string Name, int RowCount);

internal sealed record ParsedImportFile(
    IReadOnlyList<string> FileErrors,
    IReadOnlyList<ParsedImportRow> Rows,
    IReadOnlyList<ImportSheetSummary> Sheets,
    IReadOnlyList<string> SkippedSheets)
{
    /// <summary>True when rows come from more than one worksheet (e.g. one sheet per month): messages then name the sheet.</summary>
    public bool IsMultiSheet => Sheets.Count > 1;
}

/// <summary>
/// Reads an .xlsx workbook into <see cref="ParsedImportRow"/>s. Error messages use the current UI culture.
/// <para>
/// Every visible sheet is read (except the template's instructions/lists sheets), so a workbook with one tab
/// per month works as is, and so does the template: sheets without any recognised header (notes, summaries)
/// are skipped and reported, while sheets with only some of the required columns are an error, so a typo
/// in one month's header cannot silently drop that month.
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

    public static ParsedImportFile Read(byte[] content)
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

        using (workbook)
        {
            var candidates = workbook.Worksheets
                .Where(ws => ws.Visibility == XLWorksheetVisibility.Visible
                    && !TransactionImportFormat.IgnoredSheetNames.Contains(TransactionImportFormat.Normalize(ws.Name)))
                .ToList();

            var culture = CultureInfo.CurrentUICulture;
            var fileErrors = new List<string>();
            var rows = new List<ParsedImportRow>();
            var sheets = new List<ImportSheetSummary>();
            var skipped = new List<string>();

            foreach (var worksheet in candidates)
            {
                var (headerRow, columns) = FindHeader(worksheet);
                if (headerRow is null)
                {
                    if (worksheet.FirstRowUsed() is not null)
                        skipped.Add(worksheet.Name);
                    continue;
                }

                var missing = MissingColumns(columns);
                if (missing.Count > 0)
                {
                    var labels = string.Join(", ", missing.Select(c => TransactionImportFormat.HeaderLabel(c, culture)));
                    fileErrors.Add(candidates.Count == 1
                        ? Messages.Get("ImportMissingColumns", labels)
                        : Messages.Get("ImportSheetMissingColumns", worksheet.Name, labels));
                    continue;
                }

                // Day-of-month column without a full date column: month and year must come from the sheet name.
                (int Year, int Month)? sheetMonth = null;
                if (!columns.ContainsKey(ImportColumn.Date))
                {
                    sheetMonth = TransactionImportFormat.ParseSheetMonth(worksheet.Name);
                    if (sheetMonth is null)
                    {
                        fileErrors.Add(Messages.Get("ImportSheetMonthUnknown", worksheet.Name));
                        continue;
                    }
                }

                var layout = new SheetLayout(worksheet.Name, columns, sheetMonth);
                var sheetRows = 0;
                var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;
                for (var rowNumber = headerRow.Value + 1; rowNumber <= lastRow; rowNumber++)
                {
                    var cells = columns.ToDictionary(c => c.Key, c => worksheet.Cell(rowNumber, c.Value));
                    if (IsIgnorableRow(cells))
                        continue;

                    if (rows.Count == TransactionImportFormat.MaxRows)
                        return FileError(Messages.Get("ImportTooManyRows", TransactionImportFormat.MaxRows));

                    rows.Add(ParseRow(layout, rowNumber, cells));
                    sheetRows++;
                }

                if (sheetRows > 0)
                    sheets.Add(new ImportSheetSummary(worksheet.Name, sheetRows));
            }

            if (fileErrors.Count > 0)
                return new ParsedImportFile(fileErrors, [], [], skipped);

            if (rows.Count == 0)
            {
                // Nothing looked like a transactions sheet: explain which columns are expected.
                var expected = string.Join(", ", TransactionImportFormat.RequiredColumns.Select(c => TransactionImportFormat.HeaderLabel(c, culture)));
                return new ParsedImportFile(
                    [sheets.Count == 0 && skipped.Count > 0 ? Messages.Get("ImportMissingColumns", expected) : Messages.Get("ImportNoRows")],
                    [], [], skipped);
            }

            return new ParsedImportFile([], rows, sheets, skipped);
        }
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

        return new ParsedImportRow(
            layout.Name,
            rowNumber,
            type,
            date,
            description.Length == 0 ? null : description,
            amount,
            string.IsNullOrEmpty(category) ? null : category,
            isOneShot,
            errors);
    }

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

    private static ParsedImportFile FileError(string message) => new([message], [], [], []);
}
