using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;
using MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using static MoneyTracker.BusinessLogic.Tests.Features.Imports.ImportWorkbookBuilder;

namespace MoneyTracker.BusinessLogic.Tests.Features.Imports;

public class ImportTransactionsCommandHandlerTests
{
    private static readonly DateTime Jan15 = new(2024, 1, 15);

    private static PaymentCategory AddCategory(MoneyTrackerDbContext db, string name, string code)
    {
        var category = new PaymentCategory { Id = Guid.NewGuid(), Name = name, NameNormalized = name.ToUpperInvariant(), Code = code };
        db.PaymentCategories.Add(category);
        db.SaveChanges();
        return category;
    }

    private static Task<TransactionImportResultDto> Import(MoneyTrackerDbContext db, byte[] file, bool includeDuplicates = false)
        => new ImportTransactionsCommandHandler(db).Handle(new ImportTransactionsCommand(file, includeDuplicates), CancellationToken.None);

    private static Task<TransactionImportPreviewDto> Preview(MoneyTrackerDbContext db, byte[] file)
        => new PreviewTransactionImportQueryHandler(db).Handle(new PreviewTransactionImportQuery(file), CancellationToken.None);

    [Fact]
    public async Task Handle_Should_ImportRows_And_LinkExistingCategoryByNameOrCode()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = AddCategory(db, "Spesa alimentare", "FOOD");
        var home = AddCategory(db, "Casa", "HOME");

        var result = await Import(db, Build(ItalianHeaders,
            Expense(Jan15, "Supermercato", 54.30m, "spesa alimentare"),
            Expense(Jan15, "Frigorifero", 649m, "home", "Sì"),
            Income(Jan15, "Stipendio", 1850m)));

        Assert.Equal(2, result.ImportedExpenses);
        Assert.Equal(1, result.ImportedIncomes);
        Assert.Empty(result.CreatedCategories);

        var payments = await db.Payments.OrderBy(p => p.Amount).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(food.Id, payments[0].PaymentCategoryId);
        Assert.Equal("SUPERMERCATO", payments[0].DescriptionNormalized);
        Assert.Equal(Jan15, payments[0].Date);
        Assert.False(payments[0].IsOneShot);
        Assert.Equal(home.Id, payments[1].PaymentCategoryId);
        Assert.True(payments[1].IsOneShot);
        Assert.All(payments, p => Assert.StartsWith("import:", p.IdempotencyKey));

        var income = await db.Incomes.SingleAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1850m, income.Amount);
        Assert.StartsWith("import:", income.IdempotencyKey);
    }

    [Fact]
    public async Task Handle_Should_CreateMissingCategoriesOnce_WithUniqueCodes()
    {
        using var db = InMemoryDbContextFactory.Create();
        AddCategory(db, "Bollo", "BOLLE");

        var result = await Import(db, Build(ItalianHeaders,
            Expense(Jan15, "Luce", 80m, "Bollette"),
            Expense(Jan15, "Gas", 60m, "bollette"),
            Expense(Jan15, "Caffè", 1.2m, "Bar & caffè")));

        Assert.Equal(["Bar & caffè", "Bollette"], result.CreatedCategories);

        var created = await db.PaymentCategories.Where(c => c.Name != "Bollo").OrderBy(c => c.Name).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["BARCA", "BOLL2"], created.Select(c => c.Code));
        Assert.Equal("BOLLETTE", created[1].NameNormalized);
        Assert.Equal(2, await db.Payments.CountAsync(p => p.PaymentCategoryId == created[1].Id, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_Should_SkipEverything_When_SameFileIsImportedTwice()
    {
        using var db = InMemoryDbContextFactory.Create();
        var file = Build(ItalianHeaders,
            Expense(Jan15, "Caffè", 1.2m, "Bar"),
            Expense(Jan15, "Caffè", 1.2m, "Bar"),
            Income(Jan15, "Stipendio", 1850m));

        await Import(db, file);
        var second = await Import(db, file);

        Assert.Equal(0, second.ImportedExpenses + second.ImportedIncomes);
        Assert.Equal(3, second.SkippedAlreadyImported);
        Assert.Equal(2, await db.Payments.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, await db.PaymentCategories.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_Should_ImportOnlyNewRows_When_FileGrows()
    {
        using var db = InMemoryDbContextFactory.Create();
        await Import(db, Build(ItalianHeaders, Income(Jan15, "Stipendio", 1850m)));

        var result = await Import(db, Build(ItalianHeaders,
            Income(Jan15, "Stipendio", 1850m),
            Income(Jan15.AddMonths(1), "Stipendio", 1850m)));

        Assert.Equal(1, result.ImportedIncomes);
        Assert.Equal(1, result.SkippedAlreadyImported);
        Assert.Equal(2, await db.Incomes.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_Should_NotReimport_RowsDeletedAfterImport()
    {
        using var db = InMemoryDbContextFactory.Create();
        var file = Build(ItalianHeaders, Income(Jan15, "Stipendio", 1850m));
        await Import(db, file);

        var income = await db.Incomes.SingleAsync(cancellationToken: TestContext.Current.CancellationToken);
        income.IsDeleted = true;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await Import(db, file);

        Assert.Equal(0, result.ImportedIncomes);
        Assert.Equal(1, result.SkippedAlreadyImported);
    }

    [Fact]
    public async Task Handle_Should_SkipPossibleDuplicates_UnlessRequested()
    {
        using var db = InMemoryDbContextFactory.Create();
        db.Incomes.Add(new Income { Id = Guid.NewGuid(), Description = "Stipendio", DescriptionNormalized = "STIPENDIO", Amount = 1850m, Date = Jan15 });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var file = Build(ItalianHeaders, Income(Jan15, " stipendio ", 1850m), Income(Jan15, "Stipendio", 1850m));

        var skipped = await Import(db, file);
        Assert.Equal(1, skipped.ImportedIncomes);
        Assert.Equal(1, skipped.SkippedPossibleDuplicates);

        using var db2 = InMemoryDbContextFactory.Create();
        db2.Incomes.Add(new Income { Id = Guid.NewGuid(), Description = "Stipendio", DescriptionNormalized = "STIPENDIO", Amount = 1850m, Date = Jan15 });
        await db2.SaveChangesAsync(TestContext.Current.CancellationToken);

        var included = await Import(db2, file, includeDuplicates: true);
        Assert.Equal(2, included.ImportedIncomes);
        Assert.Equal(0, included.SkippedPossibleDuplicates);
        Assert.Equal(3, await db2.Incomes.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_Should_RefuseWholeFile_When_AnyRowIsInvalid()
    {
        using var db = InMemoryDbContextFactory.Create();

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Import(db, Build(ItalianHeaders,
            Income(Jan15, "Stipendio", 1850m),
            [Jan15, "Spesa", "Senza categoria", 10m, null, null])));

        Assert.Equal(2, ex.Errors.Count());
        Assert.Contains(ex.Errors, e => e.ErrorMessage.StartsWith("Row 3:"));
        Assert.Equal(0, await db.Incomes.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_Should_ImportMonthlySheets_And_NameTheSheetInErrors()
    {
        using var db = InMemoryDbContextFactory.Create();
        static byte[] Monthly(string? decemberCategory)
        {
            using var workbook = new ClosedXML.Excel.XLWorkbook();
            Fill(workbook.Worksheets.Add("Novembre 2026"), ItalianHeaders, Income(new DateTime(2026, 11, 27), "Stipendio", 1850m));
            Fill(workbook.Worksheets.Add("Dicembre 2026"), ItalianHeaders, [new DateTime(2026, 12, 1), "Spesa", "Regali", 10m, decemberCategory, null]);
            return Save(workbook);
        }

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Import(db, Monthly(null)));
        Assert.Contains(ex.Errors, e => e.ErrorMessage.StartsWith("Dicembre 2026, row 2:"));

        var result = await Import(db, Monthly("Varie"));

        Assert.Equal(1, result.ImportedIncomes);
        Assert.Equal(1, result.ImportedExpenses);
    }

    [Fact]
    public async Task Preview_Should_ListEverySheet_WithItsStatus()
    {
        using var db = InMemoryDbContextFactory.Create();
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        Fill(workbook.Worksheets.Add("Novembre 2026"), ItalianHeaders, Income(new DateTime(2026, 11, 27), "Stipendio", 1850m));
        Fill(workbook.Worksheets.Add("Dicembre 2026"), ItalianHeaders, Income(new DateTime(2026, 12, 27), "Stipendio", 1850m));
        Fill(workbook.Worksheets.Add("Note"), ["Ricordarsi il bollo"]);

        var preview = await Preview(db, Save(workbook));

        Assert.Equal(
            [("Novembre 2026", "included"), ("Dicembre 2026", "included"), ("Note", "noTransactions")],
            preview.Sheets.Select(s => (s.Name, s.Status)));
        Assert.Equal(["Novembre 2026", "Dicembre 2026"], preview.Rows.Select(r => r.Sheet));
        Assert.Equal(2, preview.ValidCount);
    }

    [Fact]
    public async Task Handle_Should_ImportOnlyTheSelectedSheets()
    {
        using var db = InMemoryDbContextFactory.Create();
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        Fill(workbook.Worksheets.Add("Dicembre 2026"), ItalianHeaders, Income(new DateTime(2026, 12, 27), "Stipendio", 1850m));
        Fill(workbook.Worksheets.Add("Proiezioni 2027"), ItalianHeaders, Income(new DateTime(2027, 1, 27), "Stipendio", 1900m));

        var result = await new ImportTransactionsCommandHandler(db).Handle(
            new ImportTransactionsCommand(Save(workbook), Sheets: ["Dicembre 2026"]), CancellationToken.None);

        Assert.Equal(1, result.ImportedIncomes);
        Assert.Equal(1850m, (await db.Incomes.SingleAsync(cancellationToken: TestContext.Current.CancellationToken)).Amount);
    }

    [Fact]
    public async Task Handle_Should_Throw_When_FileIsUnreadable()
    {
        using var db = InMemoryDbContextFactory.Create();

        await Assert.ThrowsAsync<ValidationException>(() => Import(db, [1, 2, 3]));
    }

    [Fact]
    public async Task Preview_Should_ReportStatuses_Totals_And_NewCategories_WithoutSaving()
    {
        using var db = InMemoryDbContextFactory.Create();
        AddCategory(db, "Casa", "HOME");
        await Import(db, Build(ItalianHeaders, Income(Jan15, "Stipendio", 1850m)));
        db.Payments.Add(new Payment
        {
            Id = Guid.NewGuid(), Description = "Affitto", DescriptionNormalized = "AFFITTO", Amount = 700m, Date = Jan15,
            PaymentCategoryId = (await db.PaymentCategories.SingleAsync(cancellationToken: TestContext.Current.CancellationToken)).Id
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var preview = await Preview(db, Build(ItalianHeaders,
            Income(Jan15, "Stipendio", 1850m),
            Expense(Jan15, "Affitto", 700m, "Casa"),
            Expense(new DateTime(2024, 1, 3), "Pizza", 25m, "Ristoranti"),
            Income(new DateTime(2024, 1, 31), "Rimborso", 40m),
            ["boh", "Spesa", "X", 1m, "Casa", null]));

        Assert.Empty(preview.FileErrors);
        Assert.Equal(5, preview.TotalRows);
        Assert.Equal(["alreadyImported", "possibleDuplicate", "valid", "valid", "invalid"], preview.Rows.Select(r => r.Status));
        Assert.Equal(2, preview.ValidCount);
        Assert.Equal(1, preview.InvalidCount);
        Assert.Equal(1, preview.AlreadyImportedCount);
        Assert.Equal(1, preview.PossibleDuplicateCount);
        Assert.Equal(1, preview.ExpenseCount);
        Assert.Equal(25m, preview.ExpenseTotal);
        Assert.Equal(1, preview.IncomeCount);
        Assert.Equal(40m, preview.IncomeTotal);
        Assert.Equal(["Ristoranti"], preview.NewCategories);
        Assert.True(preview.Rows[2].IsNewCategory);
        Assert.False(preview.Rows[1].IsNewCategory);
        Assert.Equal(new DateOnly(2024, 1, 3), preview.FromDate);
        Assert.Equal(new DateOnly(2024, 1, 31), preview.ToDate);
        Assert.NotEmpty(preview.Rows[4].Errors);

        Assert.Equal(1, await db.PaymentCategories.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, await db.Payments.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Preview_Should_ReturnFileErrors_InsteadOfThrowing()
    {
        using var db = InMemoryDbContextFactory.Create();

        var preview = await Preview(db, Build(["Foo"], ["bar"]));

        Assert.Single(preview.FileErrors);
        Assert.Empty(preview.Rows);
    }

    [Theory]
    [InlineData("Bollette casa", "BOLLE")]
    [InlineData("Caffè", "CAFFE")]
    [InlineData("TV", "TV")]
    [InlineData("€€€", "CAT")]
    public void GenerateUniqueCode_Should_DeriveCodeFromName(string name, string expected)
    {
        Assert.Equal(expected, ImportTransactionsCommandHandler.GenerateUniqueCode(name, new HashSet<string>()));
    }

    [Fact]
    public void GenerateUniqueCode_Should_AddSuffix_On_Clash()
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "BOLLE", "BOLL2" };

        Assert.Equal("BOLL3", ImportTransactionsCommandHandler.GenerateUniqueCode("Bollette", used));
    }
}
