using ClosedXML.Excel;

namespace MoneyTracker.BusinessLogic.Tests.Features.Imports;

/// <summary>Builds small .xlsx files in memory for import tests.</summary>
internal static class ImportWorkbookBuilder
{
    internal static readonly string[] ItalianHeaders = ["Data", "Tipo", "Descrizione", "Importo", "Categoria", "Una tantum"];

    /// <summary>Creates a workbook whose first sheet has <paramref name="headers"/> on row 1 and <paramref name="rows"/> below.</summary>
    internal static byte[] Build(string[] headers, params object?[][] rows)
        => Build("Movimenti", headers, rows);

    internal static byte[] Build(string sheetName, string[] headers, params object?[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);
        Fill(sheet, headers, rows);
        return Save(workbook);
    }

    internal static void Fill(IXLWorksheet sheet, string[] headers, params object?[][] rows)
    {
        for (var c = 0; c < headers.Length; c++)
            sheet.Cell(1, c + 1).Value = headers[c];

        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                var cell = sheet.Cell(r + 2, c + 1);
                cell.Value = rows[r][c] switch
                {
                    null => Blank.Value,
                    DateTime date => date,
                    decimal amount => (double)amount,
                    double number => number,
                    int number => number,
                    bool flag => flag,
                    var other => other.ToString()
                };
            }
        }
    }

    internal static byte[] Save(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    internal static object?[] Expense(DateTime date, string description, decimal amount, string category, string? oneOff = null)
        => [date, "Spesa", description, amount, category, oneOff];

    internal static object?[] Income(DateTime date, string description, decimal amount)
        => [date, "Entrata", description, amount, null, null];
}
