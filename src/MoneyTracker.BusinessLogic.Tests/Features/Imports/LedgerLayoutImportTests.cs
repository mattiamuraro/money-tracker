using ClosedXML.Excel;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using static MoneyTracker.BusinessLogic.Tests.Features.Imports.ImportWorkbookBuilder;

namespace MoneyTracker.BusinessLogic.Tests.Features.Imports;

/// <summary>
/// Hand-kept monthly ledger: one sheet per month, the first column is the day of the month (its header is a
/// month name that may be stale), separate income/expense amounts and an asterisk for extra expenses.
/// </summary>
public class LedgerLayoutImportTests
{
    private static readonly string[] LedgerHeaders = ["Luglio", "Causale", "Categoria", "Entrata", "Uscita", "Metodo pagamento", "Mensile/extra"];

    private static byte[] Ledger(params (string Sheet, object?[][] Rows)[] sheets)
    {
        using var workbook = new XLWorkbook();
        foreach (var (name, rows) in sheets)
            Fill(workbook.Worksheets.Add(name), LedgerHeaders, rows);
        return Save(workbook);
    }

    [Fact]
    public void Read_Should_BuildDatesFromSheetName_And_TypeFromAmountColumn()
    {
        var file = TransactionImportReader.Read(Ledger(("Dicembre 2026",
        [
            [1, "Stipendio", "Lavoro", 1850, null, "Bonifico", null],
            [3, "Spesa Esselunga", "Alimentari", null, 54.3, "Carta", null],
            [10, "Divano", "Casa", null, 600, "Carta", "*"],
        ])));

        Assert.Empty(file.FileErrors);
        Assert.All(file.Rows, r => Assert.True(r.IsValid, string.Join(" ", r.Errors)));
        Assert.Collection(file.Rows,
            r =>
            {
                Assert.Equal(ImportTransactionType.Income, r.Type);
                Assert.Equal(new DateOnly(2026, 12, 1), r.Date);
                Assert.Equal(1850m, r.Amount);
                Assert.Null(r.Category);
            },
            r =>
            {
                Assert.Equal(ImportTransactionType.Expense, r.Type);
                Assert.Equal(new DateOnly(2026, 12, 3), r.Date);
                Assert.Equal("Spesa Esselunga", r.Description);
                Assert.Equal(54.3m, r.Amount);
                Assert.Equal("Alimentari", r.Category);
                Assert.False(r.IsOneShot);
            },
            r =>
            {
                Assert.True(r.IsOneShot);
                Assert.Equal(new DateOnly(2026, 12, 10), r.Date);
            });
    }

    [Fact]
    public void Read_Should_SkipDayOnlyRows_And_TotalRows()
    {
        var file = TransactionImportReader.Read(Ledger(("Novembre 2026",
        [
            [1, "Stipendio", "Lavoro", 1850, null, null, null],
            [2, null, null, null, null, null, null],
            [3, null, null, null, null, null, null],
            [null, "Totale", null, 1850, 0, null, null],
        ])));

        Assert.Empty(file.FileErrors);
        Assert.Single(file.Rows);
    }

    [Fact]
    public void Read_Should_TreatZeroOrDashAsEmptyAmount()
    {
        var file = TransactionImportReader.Read(Ledger(("Novembre 2026",
        [
            [5, "Affitto", "Casa", 0, 700, null, null],
            [6, "Rimborso", null, 40, "-", null, null],
        ])));

        Assert.All(file.Rows, r => Assert.True(r.IsValid, string.Join(" ", r.Errors)));
        Assert.Equal([ImportTransactionType.Expense, ImportTransactionType.Income], file.Rows.Select(r => r.Type!.Value));
    }

    [Theory]
    [InlineData(31, 40, null, "day does not exist in November")]
    [InlineData(5, 40, 10, "both amounts")]
    [InlineData(5, null, null, "no amount")]
    [InlineData(40, null, 10, "day out of range")]
    public void Read_Should_FlagInvalidLedgerRows(int day, object? income, object? expense, string reason)
    {
        var file = TransactionImportReader.Read(Ledger(("Novembre 2026",
        [
            [day, "Voce", "Varie", income, expense, null, null],
        ])));

        var row = Assert.Single(file.Rows);
        Assert.False(row.IsValid, reason);
    }

    [Fact]
    public void Read_Should_RequireMonthAndYearInSheetName_When_FirstColumnIsTheDay()
    {
        var file = TransactionImportReader.Read(Ledger(("Foglio1", [[1, "Stipendio", null, 1850, null, null, null]])));

        var error = Assert.Single(file.FileErrors);
        Assert.Contains("month and year", error);
        Assert.Equal(ImportSheetStatus.Unreadable, Assert.Single(file.Sheets).Status);
    }

    [Theory]
    [InlineData("Dicembre 2026", 2026, 12)]
    [InlineData("luglio 2025", 2025, 7)]
    [InlineData("Jul 2026", 2026, 7)]
    [InlineData("2026-03", 2026, 3)]
    [InlineData("03-2026", 2026, 3)]
    [InlineData("Spese Settembre 2026", 2026, 9)]
    public void ParseSheetMonth_Should_RecognizeCommonNames(string name, int year, int month)
    {
        Assert.Equal((year, month), TransactionImportFormat.ParseSheetMonth(name));
    }

    [Theory]
    [InlineData("Dicembre")]
    [InlineData("2026")]
    [InlineData("Riepilogo")]
    public void ParseSheetMonth_Should_ReturnNull_WithoutMonthAndYear(string name)
    {
        Assert.Null(TransactionImportFormat.ParseSheetMonth(name));
    }

    [Fact]
    public async Task Import_Should_StoreLedgerRows_FromSeveralMonths()
    {
        using var db = InMemoryDbContextFactory.Create();
        var file = Ledger(
            ("Novembre 2026", [[27, "Stipendio", "Lavoro", 1850, null, "Bonifico", null]]),
            ("Dicembre 2026", [[3, "Spesa", "Alimentari", null, 54.3, "Carta", null], [10, "Divano", "Casa", null, 600, "Carta", "*"]]));

        var result = await new ImportTransactionsCommandHandler(db).Handle(new ImportTransactionsCommand(file), CancellationToken.None);

        Assert.Equal(1, result.ImportedIncomes);
        Assert.Equal(2, result.ImportedExpenses);
        Assert.Equal(["Alimentari", "Casa"], result.CreatedCategories);
        Assert.Single(db.Payments, p => p.IsOneShot && p.Date == new DateTime(2026, 12, 10));
        Assert.Single(db.Incomes, i => i.Date == new DateTime(2026, 11, 27));
    }
}
