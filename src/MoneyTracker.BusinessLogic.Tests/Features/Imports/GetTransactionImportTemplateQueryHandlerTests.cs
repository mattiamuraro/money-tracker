using System.Globalization;
using ClosedXML.Excel;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using MoneyTracker.BusinessLogic.Features.Imports.GetTransactionImportTemplate;
using MoneyTracker.BusinessLogic.Tests.TestUtilities;
using MoneyTracker.Data;

namespace MoneyTracker.BusinessLogic.Tests.Features.Imports;

public class GetTransactionImportTemplateQueryHandlerTests
{
    private static async Task<byte[]> BuildTemplate(string culture, params string[] categories)
    {
        using var db = InMemoryDbContextFactory.Create();
        foreach (var name in categories)
            db.PaymentCategories.Add(new PaymentCategory { Id = Guid.NewGuid(), Name = name, NameNormalized = name.ToUpperInvariant(), Code = name[..3].ToUpperInvariant() });
        await db.SaveChangesAsync();

        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            return await new GetTransactionImportTemplateQueryHandler(db).Handle(new GetTransactionImportTemplateQuery(), CancellationToken.None);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("it-IT", "Movimenti", "Data", "Una tantum")]
    [InlineData("en-US", "Transactions", "Date", "One-off")]
    public async Task Handle_Should_BuildLocalizedTemplate(string culture, string sheetName, string firstHeader, string lastHeader)
    {
        using var workbook = new XLWorkbook(new MemoryStream(await BuildTemplate(culture, "Casa", "Bollette")));

        var sheet = workbook.Worksheet(1);
        Assert.Equal(sheetName, sheet.Name);
        Assert.Equal(firstHeader, sheet.Cell(1, 1).GetString());
        Assert.Equal(lastHeader, sheet.Cell(1, 6).GetString());
        Assert.Equal(1, sheet.LastRowUsed()!.RowNumber());
        Assert.True(sheet.DataValidations.Count() >= 3);

        var lists = workbook.Worksheet(3);
        Assert.Equal(XLWorksheetVisibility.Hidden, lists.Visibility);
        Assert.Equal(["Bollette", "Casa"], new[] { lists.Cell(1, 3).GetString(), lists.Cell(2, 3).GetString() });
    }

    [Fact]
    public async Task Handle_Should_ProduceAFile_ThatTheImportCanRead_OnceFilled()
    {
        using var workbook = new XLWorkbook(new MemoryStream(await BuildTemplate("it-IT", "Casa")));
        var sheet = workbook.Worksheet(1);
        sheet.Cell(2, 1).Value = new DateTime(2024, 3, 1);
        sheet.Cell(2, 2).Value = "Spesa";
        sheet.Cell(2, 3).Value = "Affitto";
        sheet.Cell(2, 4).Value = 700;
        sheet.Cell(2, 5).Value = "Casa";

        var file = TransactionImportReader.Read(ImportWorkbookBuilder.Save(workbook));

        Assert.Empty(file.FileErrors);
        var row = Assert.Single(file.Rows);
        Assert.True(row.IsValid, string.Join(" ", row.Errors));
        Assert.Equal(new DateOnly(2024, 3, 1), row.Date);
    }

    [Fact]
    public async Task Handle_Should_Work_WithoutCategories()
    {
        using var workbook = new XLWorkbook(new MemoryStream(await BuildTemplate("en-US")));

        Assert.Equal("Transactions", workbook.Worksheet(1).Name);
    }
}
