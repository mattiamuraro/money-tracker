using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using MoneyTracker.BusinessLogic.Features.Imports.ImportTransactions;
using MoneyTracker.BusinessLogic.Features.Imports.PreviewTransactionImport;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;
using MoneyTracker.Data.EntityFramework;
using static MoneyTracker.BusinessLogic.Tests.Features.Imports.ImportWorkbookBuilder;

namespace MoneyTracker.BusinessLogic.Tests.Features.Imports;

/// <summary>Rows with errors can be fixed or skipped in the app, without editing the file.</summary>
public class RowCorrectionImportTests
{
    private static readonly DateTime Day = new(2026, 12, 3);

    private static PaymentCategory AddCategory(MoneyTrackerDbContext db, string name, string code)
    {
        var category = new PaymentCategory { Id = Guid.NewGuid(), Name = name, NameNormalized = name.ToUpperInvariant(), Code = code };
        db.PaymentCategories.Add(category);
        db.SaveChanges();
        return category;
    }

    /// <summary>Row 2 is fine, row 3 has a bad date and no category, row 4 has a negative amount.</summary>
    private static byte[] File() => Build(ItalianHeaders,
        Expense(Day, "Esselunga", 54.3m, "Alimentari"),
        ["31/02/2026", "Spesa", "Benzina", 60m, null, null],
        [Day, "Entrata", "Rimborso", -10m, null, null]);

    private static Task<TransactionImportPreviewDto> Preview(MoneyTrackerDbContext db, params RowCorrection[] corrections)
        => new PreviewTransactionImportQueryHandler(db).Handle(
            new PreviewTransactionImportQuery(File(), RowCorrections: corrections), CancellationToken.None);

    private static Task<TransactionImportResultDto> Import(MoneyTrackerDbContext db, params RowCorrection[] corrections)
        => new ImportTransactionsCommandHandler(db).Handle(
            new ImportTransactionsCommand(File(), RowCorrections: corrections), CancellationToken.None);

    private static readonly RowCorrection FixedFuel = new(
        "Movimenti", 3, Type: "expense", Date: new DateOnly(2026, 2, 28), Description: "Benzina", Amount: 60m, Category: "alimentari");

    private static readonly RowCorrection FixedRefund = new(
        "Movimenti", 4, Type: "income", Date: new DateOnly(2026, 12, 3), Description: "Rimborso", Amount: 10m);

    [Fact]
    public async Task Preview_Should_UseTheCorrectedValues_And_MarkTheRows()
    {
        using var db = InMemoryDbContextFactory.Create();
        AddCategory(db, "Alimentari", "FOOD");

        var preview = await Preview(db, FixedFuel, FixedRefund);

        Assert.Equal(0, preview.InvalidCount);
        Assert.Equal(3, preview.ValidCount);
        var fuel = preview.Rows.Single(r => r.RowNumber == 3);
        Assert.True(fuel.IsCorrected);
        Assert.Equal("valid", fuel.Status);
        Assert.Equal(new DateOnly(2026, 2, 28), fuel.Date);
        Assert.Equal("Alimentari", fuel.Category);
        Assert.False(fuel.IsNewCategory);
        Assert.False(preview.Rows.Single(r => r.RowNumber == 2).IsCorrected);
    }

    [Fact]
    public async Task Preview_Should_ValidateCorrections_WithTheFileRules()
    {
        using var db = InMemoryDbContextFactory.Create();

        var preview = await Preview(db, FixedFuel with { Amount = 0m, Description = " " }, FixedRefund with { Type = "boh" });

        var fuel = preview.Rows.Single(r => r.RowNumber == 3);
        Assert.Equal("invalid", fuel.Status);
        Assert.True(fuel.IsCorrected);
        Assert.Equal(2, fuel.Errors.Count);
        Assert.Equal("invalid", preview.Rows.Single(r => r.RowNumber == 4).Status);
    }

    [Fact]
    public async Task Skipped_Rows_Are_NotImported_And_DoNotBlockTheImport()
    {
        using var db = InMemoryDbContextFactory.Create();
        AddCategory(db, "Alimentari", "FOOD");
        RowCorrection[] corrections = [new("Movimenti", 3, Skip: true), new("Movimenti", 4, Skip: true)];

        var preview = await Preview(db, corrections);
        Assert.Equal(2, preview.SkippedCount);
        Assert.Equal(0, preview.InvalidCount);
        Assert.All(preview.Rows.Where(r => r.RowNumber > 2), r => Assert.Equal("skipped", r.Status));

        var result = await Import(db, corrections);

        Assert.Equal(1, result.ImportedExpenses);
        Assert.Equal(2, result.SkippedByUser);
        Assert.Equal(["Esselunga"], await db.Payments.Select(p => p.Description).ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Import_Should_StoreCorrectedRows_And_SkipThemOnReimport()
    {
        using var db = InMemoryDbContextFactory.Create();
        AddCategory(db, "Alimentari", "FOOD");

        var first = await Import(db, FixedFuel, FixedRefund);
        Assert.Equal(2, first.ImportedExpenses);
        Assert.Equal(1, first.ImportedIncomes);
        var fuel = await db.Payments.SingleAsync(p => p.Description == "Benzina", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new DateTime(2026, 2, 28), fuel.Date);
        Assert.Equal(10m, (await db.Incomes.SingleAsync(cancellationToken: TestContext.Current.CancellationToken)).Amount);

        var again = await Import(db, FixedFuel, FixedRefund);
        Assert.Equal(0, again.ImportedExpenses + again.ImportedIncomes);
        Assert.Equal(3, again.SkippedAlreadyImported);
    }

    [Fact]
    public async Task Import_Should_StillRefuse_When_SomeErrorIsNotCorrected()
    {
        using var db = InMemoryDbContextFactory.Create();

        await Assert.ThrowsAsync<ValidationException>(() => Import(db, FixedFuel));
        Assert.Empty(db.Payments);
    }

    [Fact]
    public async Task Corrected_Categories_AreMatched_LikeFileCategories()
    {
        using var db = InMemoryDbContextFactory.Create();

        var preview = await Preview(db, FixedFuel with { Category = "Carburante" }, FixedRefund);

        Assert.Contains(preview.UnmatchedCategories, u => u.Name == "Carburante");
        Assert.Contains("Carburante", preview.NewCategories);
    }

    [Fact]
    public async Task Rows_WithoutDescriptionOrAmount_AreSkippedAutomatically_And_CanBeFixed()
    {
        using var db = InMemoryDbContextFactory.Create();
        AddCategory(db, "Alimentari", "FOOD");
        var file = Build(ItalianHeaders,
            Expense(Day, "Esselunga", 54.3m, "Alimentari"),
            [Day, "Spesa", null, 10m, "Alimentari", null],
            [Day, "Spesa", "Da definire", null, "Alimentari", null]);

        var preview = await new PreviewTransactionImportQueryHandler(db).Handle(new PreviewTransactionImportQuery(file), CancellationToken.None);
        Assert.Equal(0, preview.InvalidCount);
        Assert.Equal(2, preview.SkippedCount);
        Assert.All(preview.Rows.Where(r => r.RowNumber > 2), r =>
        {
            Assert.Equal("skipped", r.Status);
            Assert.NotNull(r.SkipReason);
            Assert.Empty(r.Errors);
        });

        var fix = new RowCorrection("Movimenti", 4, Type: "expense", Date: DateOnly.FromDateTime(Day), Description: "Da definire", Amount: 7m, Category: "Alimentari");
        var result = await new ImportTransactionsCommandHandler(db).Handle(
            new ImportTransactionsCommand(file, RowCorrections: [fix]), CancellationToken.None);

        Assert.Equal(2, result.ImportedExpenses);
        Assert.Equal(1, result.SkippedByUser);
    }

    [Fact]
    public async Task Corrections_ForRowsNotInTheFile_AreIgnored()
    {
        using var db = InMemoryDbContextFactory.Create();

        var preview = await Preview(db, FixedFuel with { RowNumber = 99 }, FixedRefund with { Sheet = "Altro" });

        Assert.Equal(2, preview.InvalidCount);
        Assert.DoesNotContain(preview.Rows, r => r.IsCorrected);
    }
}
