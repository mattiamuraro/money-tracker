using ClosedXML.Excel;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using static MoneyTracker.BusinessLogic.Tests.Features.Imports.ImportWorkbookBuilder;

namespace MoneyTracker.BusinessLogic.Tests.Features.Imports;

public class TransactionImportReaderTests
{
    [Fact]
    public void Read_Should_ParseExpenseAndIncome_When_RowsAreValid()
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders,
            Expense(new DateTime(2024, 1, 15), "Supermercato", 54.30m, "Spesa alimentare", "No"),
            Income(new DateTime(2024, 1, 27), "Stipendio", 1850m)));

        Assert.Empty(file.FileErrors);
        Assert.Collection(file.Rows,
            row =>
            {
                Assert.True(row.IsValid);
                Assert.Equal(2, row.RowNumber);
                Assert.Equal(ImportTransactionType.Expense, row.Type);
                Assert.Equal(new DateOnly(2024, 1, 15), row.Date);
                Assert.Equal("Supermercato", row.Description);
                Assert.Equal(54.30m, row.Amount);
                Assert.Equal("Spesa alimentare", row.Category);
                Assert.False(row.IsOneShot);
            },
            row =>
            {
                Assert.True(row.IsValid);
                Assert.Equal(ImportTransactionType.Income, row.Type);
                Assert.Equal(1850m, row.Amount);
                Assert.Null(row.Category);
            });
    }

    [Fact]
    public void Read_Should_AcceptEnglishHeadersInAnyOrder_And_TextValues()
    {
        var file = TransactionImportReader.Read(Build(
            ["Amount", "Description", "Type", "Date", "One-off", "Category"],
            ["1.234,56", "New fridge", "Expense", "20/01/2024", "Yes", "Home"],
            ["99.90", "Refund", "income", "2024-02-03", null, null]));

        Assert.Empty(file.FileErrors);
        Assert.All(file.Rows, row => Assert.True(row.IsValid, string.Join(" ", row.Errors)));
        Assert.Equal(1234.56m, file.Rows[0].Amount);
        Assert.Equal(new DateOnly(2024, 1, 20), file.Rows[0].Date);
        Assert.True(file.Rows[0].IsOneShot);
        Assert.Equal(new DateOnly(2024, 2, 3), file.Rows[1].Date);
        Assert.Equal(99.90m, file.Rows[1].Amount);
    }

    [Fact]
    public void Read_Should_SkipEmptyRows_And_KeepSpreadsheetRowNumbers()
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders,
            Income(new DateTime(2024, 1, 1), "A", 1m),
            [null, null, null, null, null, null],
            Income(new DateTime(2024, 1, 2), "B", 2m)));

        Assert.Equal([2, 4], file.Rows.Select(r => r.RowNumber));
    }

    [Fact]
    public void Read_Should_ReportMissingColumns()
    {
        var file = TransactionImportReader.Read(Build(["Data", "Descrizione"], [new DateTime(2024, 1, 1), "A"]));

        var error = Assert.Single(file.FileErrors);
        Assert.Contains("Type", error);
        Assert.Contains("Amount", error);
        Assert.Empty(file.Rows);
    }

    [Fact]
    public void Read_Should_ReportInvalidFile_When_ContentIsNotXlsx()
    {
        var file = TransactionImportReader.Read("not an excel file"u8.ToArray());

        Assert.Single(file.FileErrors);
    }

    [Fact]
    public void Read_Should_ReportNoRows_When_OnlyHeaderIsPresent()
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders));

        Assert.Single(file.FileErrors);
    }

    [Fact]
    public void Read_Should_IgnoreTemplateServiceSheets()
    {
        using var workbook = new XLWorkbook();
        Fill(workbook.Worksheets.Add("Movimenti"), ItalianHeaders, Income(new DateTime(2024, 1, 1), "A", 1m));
        Fill(workbook.Worksheets.Add("Istruzioni"), ["Come compilare"], ["Data", "Tipo", "Descrizione", "Importo"]);

        var file = TransactionImportReader.Read(Save(workbook));

        Assert.Empty(file.FileErrors);
        Assert.Single(file.Rows);
        Assert.Equal(["Movimenti"], file.Sheets.Select(s => s.Name));
    }

    [Fact]
    public void Read_Should_ReadEverySheet_When_WorkbookHasOneTabPerMonth()
    {
        using var workbook = new XLWorkbook();
        Fill(workbook.Worksheets.Add("Settembre 2026"), ItalianHeaders,
            Income(new DateTime(2026, 9, 27), "Stipendio", 1850m),
            Expense(new DateTime(2026, 9, 3), "Spesa", 40m, "Alimentari"));
        Fill(workbook.Worksheets.Add("Ottobre 2026"), ItalianHeaders,
            Expense(new DateTime(2026, 10, 5), "Spesa", 40m, "Alimentari"));
        workbook.Worksheets.Add("Novembre 2026");
        Fill(workbook.Worksheets.Add("Riepilogo"), ["Totale anno"], [12345]);

        var file = TransactionImportReader.Read(Save(workbook));

        Assert.Empty(file.FileErrors);
        Assert.Equal(3, file.Rows.Count);
        Assert.Equal(["Settembre 2026", "Settembre 2026", "Ottobre 2026"], file.Rows.Select(r => r.Sheet));
        Assert.Equal([2, 3, 2], file.Rows.Select(r => r.RowNumber));
        Assert.Equal(
            [("Settembre 2026", ImportSheetStatus.Included, 2), ("Ottobre 2026", ImportSheetStatus.Included, 1), ("Riepilogo", ImportSheetStatus.NoTransactions, 0)],
            file.Sheets.Select(s => (s.Name, s.Status, s.RowCount)));
        Assert.True(file.IsMultiSheet);
    }

    [Fact]
    public void Read_Should_FindHeader_BelowATitleRow()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Dicembre 2026");
        sheet.Cell(1, 1).Value = "Dicembre 2026";
        for (var c = 0; c < ItalianHeaders.Length; c++)
            sheet.Cell(3, c + 1).Value = ItalianHeaders[c];
        sheet.Cell(4, 1).Value = new DateTime(2026, 12, 24);
        sheet.Cell(4, 2).Value = "Spesa";
        sheet.Cell(4, 3).Value = "Regali";
        sheet.Cell(4, 4).Value = 120;
        sheet.Cell(4, 5).Value = "Natale";

        var file = TransactionImportReader.Read(Save(workbook));

        var row = Assert.Single(file.Rows);
        Assert.True(row.IsValid, string.Join(" ", row.Errors));
        Assert.Equal(4, row.RowNumber);
    }

    [Fact]
    public void Read_Should_ReportUnreadableSheet_WithItsProblem_WithoutBlockingTheOthers()
    {
        using var workbook = new XLWorkbook();
        Fill(workbook.Worksheets.Add("Settembre 2026"), ItalianHeaders, Income(new DateTime(2026, 9, 1), "A", 1m));
        Fill(workbook.Worksheets.Add("Ottobre 2026"), ["Data", "Tipo", "Descrizone", "Importo"], [new DateTime(2026, 10, 1), "Entrata", "B", 2]);

        var file = TransactionImportReader.Read(Save(workbook));

        Assert.Empty(file.FileErrors);
        Assert.Single(file.Rows);
        var october = Assert.Single(file.Sheets, s => s.Name == "Ottobre 2026");
        Assert.Equal(ImportSheetStatus.Unreadable, october.Status);
        Assert.Contains("Description", october.Problem);
    }

    private static byte[] WorkbookWithProjection()
    {
        using var workbook = new XLWorkbook();
        Fill(workbook.Worksheets.Add("Novembre 2026"), ItalianHeaders, Income(new DateTime(2026, 11, 27), "Stipendio", 1850m));
        Fill(workbook.Worksheets.Add("Dicembre 2026"), ItalianHeaders,
            Income(new DateTime(2026, 12, 27), "Stipendio", 1850m),
            Expense(new DateTime(2026, 12, 3), "Spesa", 40m, "Alimentari"));
        Fill(workbook.Worksheets.Add("Proiezioni 2027"), ItalianHeaders, Income(new DateTime(2027, 1, 27), "Stipendio", 1900m));
        return Save(workbook);
    }

    [Fact]
    public void Read_Should_ImportOnlySelectedSheets_And_StillCountTheOthers()
    {
        var file = TransactionImportReader.Read(WorkbookWithProjection(), ["Novembre 2026", "Dicembre 2026"]);

        Assert.Empty(file.FileErrors);
        Assert.Equal(3, file.Rows.Count);
        Assert.DoesNotContain(file.Rows, r => r.Sheet == "Proiezioni 2027");
        Assert.Equal(
            [("Novembre 2026", ImportSheetStatus.Included, 1), ("Dicembre 2026", ImportSheetStatus.Included, 2), ("Proiezioni 2027", ImportSheetStatus.Excluded, 1)],
            file.Sheets.Select(s => (s.Name, s.Status, s.RowCount)));
    }

    [Fact]
    public void Read_Should_ImportEveryReadableSheet_When_NoSelectionIsGiven()
    {
        var file = TransactionImportReader.Read(WorkbookWithProjection(), []);

        Assert.Equal(4, file.Rows.Count);
        Assert.All(file.Sheets, s => Assert.Equal(ImportSheetStatus.Included, s.Status));
    }

    [Fact]
    public void Read_Should_AskToSelectASheet_When_SelectionMatchesNothing()
    {
        var file = TransactionImportReader.Read(WorkbookWithProjection(), ["Riepilogo"]);

        Assert.Single(file.FileErrors);
        Assert.Empty(file.Rows);
        Assert.Equal(3, file.Sheets.Count);
        Assert.All(file.Sheets, s => Assert.Equal(ImportSheetStatus.Excluded, s.Status));
    }

    [Theory]
    [InlineData("Bonifico", "2024-01-01", "10", "Cat", "type")]
    [InlineData("Spesa", "31/02/2024", "10", "Cat", "date")]
    [InlineData("Spesa", "2024-01-01", "-10", "Cat", "amount")]
    [InlineData("Spesa", "2024-01-01", "10.123", "Cat", "amount")]
    [InlineData("Spesa", "2024-01-01", "abc", "Cat", "amount")]
    [InlineData("Spesa", "2024-01-01", "10", "", "category")]
    [InlineData("Spesa", "1850-01-01", "10", "Cat", "date")]
    public void Read_Should_FlagInvalidRow(string type, string date, string amount, string category, string reason)
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders, [date, type, "Desc", amount, category, null]));

        var row = Assert.Single(file.Rows);
        Assert.False(row.IsValid, reason);
        Assert.Single(row.Errors);
    }

    [Fact]
    public void Read_Should_CollectEveryError_On_TheSameRow()
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders, [null, "?", "Desc", "abc", null, null]));

        var row = Assert.Single(file.Rows);
        Assert.Equal(3, row.Errors.Count);
    }

    [Theory]
    [InlineData(null, "10")]
    [InlineData("   ", "10")]
    [InlineData("Desc", null)]
    [InlineData("Desc", "0")]
    [InlineData("Desc", "-")]
    [InlineData(null, null)]
    public void Read_Should_SkipRows_WithoutDescriptionOrAmount(string? description, string? amount)
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders,
            ["31/02/2024", "Spesa", description, amount, null, null]));

        var row = Assert.Single(file.Rows);
        Assert.True(row.IsSkipped);
        Assert.False(row.IsValid);
        Assert.Empty(row.Errors);
        Assert.NotNull(row.SkipReason);
    }

    [Fact]
    public void Read_Should_SkipLedgerRows_WithNeitherIncomeNorExpense()
    {
        var file = TransactionImportReader.Read(Build("Luglio 2026",
            ["Luglio", "Causale", "Categoria", "Entrata", "Uscita"],
            [3, "Nota a margine", "Varie", null, "-"],
            [4, "Spesa", "Alimentari", null, 20m]));

        Assert.True(file.Rows[0].IsSkipped);
        Assert.True(file.Rows[1].IsValid);
    }

    [Fact]
    public void Read_Should_IgnoreCategoryAndOneOff_ForIncome()
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders,
            [new DateTime(2024, 1, 1), "Entrata", "Stipendio", 100m, "Qualcosa", "forse"]));

        var row = Assert.Single(file.Rows);
        Assert.True(row.IsValid);
        Assert.Null(row.Category);
        Assert.False(row.IsOneShot);
    }

    [Fact]
    public void Read_Should_RejectUnknownOneOffValue_ForExpense()
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders,
            Expense(new DateTime(2024, 1, 1), "Divano", 500m, "Casa", "forse")));

        Assert.False(Assert.Single(file.Rows).IsValid);
    }

    [Fact]
    public void Read_Should_ReportDescriptionTooLong()
    {
        var file = TransactionImportReader.Read(Build(ItalianHeaders,
            Income(new DateTime(2024, 1, 1), new string('x', 101), 1m)));

        Assert.False(Assert.Single(file.Rows).IsValid);
    }

    [Theory]
    [InlineData("12", "12")]
    [InlineData("12,5", "12.5")]
    [InlineData("12.50", "12.50")]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1,234.56", "1234.56")]
    [InlineData("1.234.567", "1234567")]
    [InlineData("€ 54,30", "54.30")]
    [InlineData("-3,5", "-3.5")]
    public void ParseAmountText_Should_HandleCommonFormats(string text, string expected)
    {
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), TransactionImportReader.ParseAmountText(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1-2")]
    public void ParseAmountText_Should_ReturnNull_ForGarbage(string text)
    {
        Assert.Null(TransactionImportReader.ParseAmountText(text));
    }
}
