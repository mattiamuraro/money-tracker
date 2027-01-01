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

/// <summary>File categories without an exact match can be mapped to existing ones or to a new, renamed category.</summary>
public class CategoryMappingImportTests
{
    private static readonly DateTime Day = new(2026, 12, 3);

    private static PaymentCategory AddCategory(MoneyTrackerDbContext db, string name, string code)
    {
        var category = new PaymentCategory { Id = Guid.NewGuid(), Name = name, NameNormalized = name.ToUpperInvariant(), Code = code };
        db.PaymentCategories.Add(category);
        db.SaveChanges();
        return category;
    }

    private static byte[] File() => Build(ItalianHeaders,
        Expense(Day, "Esselunga", 54.3m, "Spesa"),
        Expense(Day, "Coop", 20m, "spesa"),
        Expense(Day, "Bar", 3m, "Caffè"),
        Expense(Day, "Pizzeria", 25m, "Ristorante"),
        Expense(Day, "Luce", 80m, "Bolletta"));

    private static Task<TransactionImportPreviewDto> Preview(MoneyTrackerDbContext db, params CategoryMapping[] mappings)
        => new PreviewTransactionImportQueryHandler(db).Handle(new PreviewTransactionImportQuery(File(), null, mappings), CancellationToken.None);

    private static Task<TransactionImportResultDto> Import(MoneyTrackerDbContext db, params CategoryMapping[] mappings)
        => new ImportTransactionsCommandHandler(db).Handle(new ImportTransactionsCommand(File(), CategoryMappings: mappings), CancellationToken.None);

    [Fact]
    public async Task Preview_Should_ListUnmatchedCategories_WithCountsAndSuggestions()
    {
        using var db = InMemoryDbContextFactory.Create();
        var bills = AddCategory(db, "Bollette", "BILL");
        AddCategory(db, "Alimentari", "FOOD");

        var preview = await Preview(db);

        Assert.Equal(["Bolletta", "Caffè", "Ristorante", "Spesa"], preview.UnmatchedCategories.Select(u => u.Name));
        var spesa = preview.UnmatchedCategories.Single(u => u.Name == "Spesa");
        Assert.Equal(2, spesa.RowCount);
        Assert.Equal("Spesa", spesa.NewCategoryName);
        Assert.Null(spesa.MappedCategoryId);
        var bolletta = preview.UnmatchedCategories.Single(u => u.Name == "Bolletta");
        Assert.Equal(bills.Id, bolletta.SuggestedCategoryId);
        Assert.Equal(["Bolletta", "Caffè", "Ristorante", "Spesa"], preview.NewCategories);
    }

    [Fact]
    public async Task Preview_Should_ApplyMappings_ToRowsAndNewCategories()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = AddCategory(db, "Alimentari", "FOOD");

        var preview = await Preview(db,
            new CategoryMapping("SPESA", food.Id, null),
            new CategoryMapping("Caffè", null, "Bar e ristoranti"),
            new CategoryMapping("Ristorante", null, "Bar e ristoranti"));

        var spesa = preview.UnmatchedCategories.Single(u => u.Name == "Spesa");
        Assert.Equal(food.Id, spesa.MappedCategoryId);
        Assert.Null(spesa.NewCategoryName);
        Assert.Equal(["Bar e ristoranti", "Bolletta"], preview.NewCategories);

        var esselunga = preview.Rows.Single(r => r.Description == "Esselunga");
        Assert.Equal("Alimentari", esselunga.Category);
        Assert.Equal("Spesa", esselunga.SourceCategory);
        Assert.False(esselunga.IsNewCategory);
        var bar = preview.Rows.Single(r => r.Description == "Bar");
        Assert.Equal("Bar e ristoranti", bar.Category);
        Assert.True(bar.IsNewCategory);
        Assert.Null(preview.Rows.Single(r => r.Description == "Luce").SourceCategory);
    }

    [Fact]
    public async Task Import_Should_UseExistingCategory_And_CreateOneRenamedCategoryForSeveralNames()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = AddCategory(db, "Alimentari", "FOOD");

        var result = await Import(db,
            new CategoryMapping("Spesa", food.Id, null),
            new CategoryMapping("Caffè", null, " Bar e ristoranti "),
            new CategoryMapping("Ristorante", null, "bar e ristoranti"));

        Assert.Equal(5, result.ImportedExpenses);
        Assert.Equal(["Bar e ristoranti", "Bolletta"], result.CreatedCategories);
        Assert.Equal(2, await db.Payments.CountAsync(p => p.PaymentCategoryId == food.Id, cancellationToken: TestContext.Current.CancellationToken));
        var bar = await db.PaymentCategories.SingleAsync(c => c.Name == "Bar e ristoranti", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, await db.Payments.CountAsync(p => p.PaymentCategoryId == bar.Id, cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(await db.PaymentCategories.AnyAsync(c => c.Name == "Spesa" || c.Name == "Caffè", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Import_Should_ReuseExistingCategory_When_NewNameMatchesIt()
    {
        using var db = InMemoryDbContextFactory.Create();
        var bills = AddCategory(db, "Bollette", "BILL");

        var result = await Import(db, new CategoryMapping("Bolletta", null, "bollette"));

        Assert.DoesNotContain("bollette", result.CreatedCategories, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(1, await db.Payments.CountAsync(p => p.PaymentCategoryId == bills.Id, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Mappings_ShouldNotChange_WhatCountsAsAlreadyImported()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = AddCategory(db, "Alimentari", "FOOD");
        await Import(db);

        var again = await Import(db, new CategoryMapping("Spesa", food.Id, null));

        Assert.Equal(0, again.ImportedExpenses);
        Assert.Equal(5, again.SkippedAlreadyImported);
    }

    [Fact]
    public async Task Preview_Should_ReportInvalidMappings()
    {
        using var db = InMemoryDbContextFactory.Create();

        var preview = await Preview(db,
            new CategoryMapping("Spesa", Guid.NewGuid(), null),
            new CategoryMapping("Caffè", null, "  "),
            new CategoryMapping("Bolletta", null, new string('x', 51)));

        Assert.Equal(3, preview.FileErrors.Count);
        Assert.Contains(preview.FileErrors, e => e.Contains("Spesa"));
    }

    [Fact]
    public async Task Import_Should_Refuse_InvalidMappings()
    {
        using var db = InMemoryDbContextFactory.Create();

        await Assert.ThrowsAsync<ValidationException>(() => Import(db, new CategoryMapping("Spesa", Guid.NewGuid(), null)));
        Assert.Equal(0, await db.Payments.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Perfect_Matches_IgnoringAccentsSpacesAndPunctuation_AreNotAskedFor()
    {
        using var db = InMemoryDbContextFactory.Create();
        var food = AddCategory(db, "Spesa alimentare", "FOOD");
        var coffee = AddCategory(db, "Caffe", "CAFE");
        var file = Build(ItalianHeaders,
            Expense(Day, "Esselunga", 54.3m, "spesa-alimentare"),
            Expense(Day, "Bar", 3m, "Caffè "));

        var preview = await new PreviewTransactionImportQueryHandler(db).Handle(new PreviewTransactionImportQuery(file), CancellationToken.None);

        Assert.Empty(preview.UnmatchedCategories);
        Assert.Empty(preview.NewCategories);
        Assert.Equal("Spesa alimentare", preview.Rows.Single(r => r.Description == "Esselunga").Category);

        await new ImportTransactionsCommandHandler(db).Handle(new ImportTransactionsCommand(file), CancellationToken.None);
        Assert.Equal(food.Id, (await db.Payments.SingleAsync(p => p.Description == "Esselunga", cancellationToken: TestContext.Current.CancellationToken)).PaymentCategoryId);
        Assert.Equal(coffee.Id, (await db.Payments.SingleAsync(p => p.Description == "Bar", cancellationToken: TestContext.Current.CancellationToken)).PaymentCategoryId);
        Assert.Equal(2, await db.PaymentCategories.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("Bolletta", "Bollette")]
    [InlineData("spesa-alimentare", "Spesa alimentare")]
    [InlineData("Ristorante", "Ristoranti e bar")]
    [InlineData("Abbigliamneto", "Abbigliamento")]
    public void SuggestCategory_Should_FindSimilarNames(string source, string expected)
    {
        var categories = new[] { "Spesa alimentare", "Bollette", "Ristoranti e bar", "Abbigliamento", "Casa" }
            .Select(n => new PaymentCategory { Id = Guid.NewGuid(), Name = n, NameNormalized = n.ToUpperInvariant(), Code = "X" })
            .ToList();

        Assert.Equal(expected, TransactionImportAnalyzer.SuggestCategory(categories, source)?.Name);
    }

    [Fact]
    public void SuggestCategory_Should_ReturnNull_ForUnrelatedNames()
    {
        var categories = new[] { new PaymentCategory { Id = Guid.NewGuid(), Name = "Casa", NameNormalized = "CASA", Code = "HOME" } };

        Assert.Null(TransactionImportAnalyzer.SuggestCategory(categories, "Viaggi"));
    }
}
