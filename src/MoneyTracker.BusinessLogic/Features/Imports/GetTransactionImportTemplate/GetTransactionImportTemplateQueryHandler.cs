using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MoneyTracker.BusinessLogic.Common.Handlers;
using MoneyTracker.BusinessLogic.Features.Imports.Common;
using MoneyTracker.Data.EntityFramework;

namespace MoneyTracker.BusinessLogic.Features.Imports.GetTransactionImportTemplate;

public sealed class GetTransactionImportTemplateQueryHandler(MoneyTrackerDbContext dbContext)
    : IHandler<GetTransactionImportTemplateQuery, byte[]>
{
    private const int TemplateRows = 2000;

    public async Task<byte[]> Handle(GetTransactionImportTemplateQuery request, CancellationToken cancellationToken)
    {
        var culture = CultureInfo.CurrentUICulture;
        var italian = TransactionImportFormat.IsItalian(culture);

        var categoryNames = await dbContext.PaymentCategories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => c.Name)
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(italian ? "Movimenti" : "Transactions");
        var instructions = workbook.Worksheets.Add(italian ? "Istruzioni" : "Instructions");
        var lists = workbook.Worksheets.Add(italian ? "Liste" : "Lists");

        BuildListsSheet(lists, culture, categoryNames);
        BuildTransactionsSheet(sheet, lists, culture, categoryNames.Count);
        BuildInstructionsSheet(instructions, culture);

        sheet.SetTabActive();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void BuildListsSheet(IXLWorksheet lists, CultureInfo culture, IReadOnlyList<string> categoryNames)
    {
        lists.Cell(1, 1).Value = TransactionImportFormat.TypeLabel(ImportTransactionType.Expense, culture);
        lists.Cell(2, 1).Value = TransactionImportFormat.TypeLabel(ImportTransactionType.Income, culture);
        lists.Cell(1, 2).Value = TransactionImportFormat.BooleanLabel(false, culture);
        lists.Cell(2, 2).Value = TransactionImportFormat.BooleanLabel(true, culture);
        for (var i = 0; i < categoryNames.Count; i++)
            lists.Cell(i + 1, 3).Value = categoryNames[i];

        lists.Hide();
    }

    private static void BuildTransactionsSheet(IXLWorksheet sheet, IXLWorksheet lists, CultureInfo culture, int categoryCount)
    {
        var columns = TransactionImportFormat.AllColumns;
        for (var i = 0; i < columns.Length; i++)
            sheet.Cell(1, i + 1).Value = TransactionImportFormat.HeaderLabel(columns[i], culture);

        var header = sheet.Range(1, 1, 1, columns.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF7");
        header.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        sheet.SheetView.FreezeRows(1);

        const int first = 2;
        const int last = TemplateRows + 1;

        sheet.Range(first, 1, last, 1).Style.NumberFormat.Format = TransactionImportFormat.IsItalian(culture) ? "dd/mm/yyyy" : "yyyy-mm-dd";
        sheet.Range(first, 4, last, 4).Style.NumberFormat.Format = "#,##0.00";

        sheet.Range(first, 2, last, 2).CreateDataValidation().List(lists.Range(1, 1, 2, 1), true);
        sheet.Range(first, 6, last, 6).CreateDataValidation().List(lists.Range(1, 2, 2, 2), true);

        if (categoryCount > 0)
        {
            // Suggest existing categories but accept new names: they are created during the import.
            var categoryValidation = sheet.Range(first, 5, last, 5).CreateDataValidation();
            categoryValidation.List(lists.Range(1, 3, categoryCount, 3), true);
            categoryValidation.ShowErrorMessage = false;
        }

        sheet.Column(1).Width = 14;
        sheet.Column(2).Width = 12;
        sheet.Column(3).Width = 40;
        sheet.Column(4).Width = 14;
        sheet.Column(5).Width = 24;
        sheet.Column(6).Width = 12;
    }

    private static void BuildInstructionsSheet(IXLWorksheet sheet, CultureInfo culture)
    {
        var italian = TransactionImportFormat.IsItalian(culture);
        var expense = TransactionImportFormat.TypeLabel(ImportTransactionType.Expense, culture);
        var income = TransactionImportFormat.TypeLabel(ImportTransactionType.Income, culture);
        string Header(ImportColumn column) => TransactionImportFormat.HeaderLabel(column, culture);

        var lines = italian
            ? new[]
            {
                "Come compilare il file",
                $"Inserisci un movimento per riga nel foglio \"Movimenti\", a partire dalla riga 2. Non modificare l'intestazione.",
                "Le righe vuote vengono ignorate. Se anche una sola riga contiene errori, l'import viene bloccato e l'anteprima ti mostra cosa correggere.",
                "Puoi reimportare lo stesso file: le righe già importate vengono saltate automaticamente.",
                "Se preferisci, usa un foglio per mese (ad esempio \"Gennaio 2024\", \"Febbraio 2024\"...), ognuno con la stessa intestazione: vengono letti tutti i fogli.",
            }
            : new[]
            {
                "How to fill in the file",
                "Enter one transaction per row in the \"Transactions\" sheet, starting from row 2. Do not change the header.",
                "Empty rows are ignored. If even one row has errors the import is blocked, and the preview shows what to fix.",
                "You can import the same file again: rows already imported are skipped automatically.",
                "If you prefer, use one sheet per month (e.g. \"January 2024\", \"February 2024\"...), each with the same header: every sheet is read.",
            };

        for (var i = 0; i < lines.Length; i++)
            sheet.Cell(i + 1, 1).Value = lines[i];
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;

        var table = new (string Column, string Required, string Notes)[]
        {
            (Header(ImportColumn.Date), italian ? "Sì" : "Yes",
                italian ? "Data del movimento: una data di Excel oppure testo gg/mm/aaaa o aaaa-mm-gg." : "Transaction date: an Excel date or text as dd/mm/yyyy or yyyy-mm-dd."),
            (Header(ImportColumn.Type), italian ? "Sì" : "Yes",
                italian ? $"\"{expense}\" oppure \"{income}\"." : $"\"{expense}\" or \"{income}\"."),
            (Header(ImportColumn.Description), italian ? "Sì" : "Yes",
                italian ? "Massimo 100 caratteri." : "Up to 100 characters."),
            (Header(ImportColumn.Amount), italian ? "Sì" : "Yes",
                italian ? "Numero positivo con al massimo 2 decimali, senza segno: il tipo indica se è una spesa o un'entrata." : "Positive number with at most 2 decimals, no sign: the type tells whether it is an expense or an income."),
            (Header(ImportColumn.Category), italian ? $"Solo per {expense}" : $"{expense} only",
                italian ? "Nome di una categoria esistente (o il suo codice). Se non esiste viene creata durante l'import. Ignorata per le entrate." : "Name (or code) of an existing category. Missing categories are created during the import. Ignored for incomes."),
            (Header(ImportColumn.OneOff), "No",
                italian ? "\"Sì\" per le spese straordinarie, altrimenti \"No\" o vuoto. Ignorata per le entrate." : "\"Yes\" for exceptional expenses, otherwise \"No\" or empty. Ignored for incomes."),
        };

        var top = lines.Length + 2;
        sheet.Cell(top, 1).Value = italian ? "Colonna" : "Column";
        sheet.Cell(top, 2).Value = italian ? "Obbligatoria" : "Required";
        sheet.Cell(top, 3).Value = italian ? "Valori ammessi" : "Accepted values";
        sheet.Range(top, 1, top, 3).Style.Font.Bold = true;
        sheet.Range(top, 1, top, 3).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF7");

        for (var i = 0; i < table.Length; i++)
        {
            sheet.Cell(top + 1 + i, 1).Value = table[i].Column;
            sheet.Cell(top + 1 + i, 2).Value = table[i].Required;
            sheet.Cell(top + 1 + i, 3).Value = table[i].Notes;
        }

        var exampleTop = top + table.Length + 2;
        sheet.Cell(exampleTop, 1).Value = italian ? "Esempio" : "Example";
        sheet.Cell(exampleTop, 1).Style.Font.Bold = true;

        var columns = TransactionImportFormat.AllColumns;
        for (var i = 0; i < columns.Length; i++)
            sheet.Cell(exampleTop + 1, i + 1).Value = Header(columns[i]);
        sheet.Range(exampleTop + 1, 1, exampleTop + 1, columns.Length).Style.Font.Bold = true;

        var examples = new (DateTime Date, string Type, string Description, double Amount, string Category, string OneOff)[]
        {
            (new DateTime(2024, 1, 15), expense, italian ? "Supermercato" : "Groceries", 54.30, italian ? "Spesa alimentare" : "Food", TransactionImportFormat.BooleanLabel(false, culture)),
            (new DateTime(2024, 1, 20), expense, italian ? "Nuovo frigorifero" : "New fridge", 649, italian ? "Casa" : "Home", TransactionImportFormat.BooleanLabel(true, culture)),
            (new DateTime(2024, 1, 27), income, italian ? "Stipendio" : "Salary", 1850, string.Empty, string.Empty),
        };

        for (var i = 0; i < examples.Length; i++)
        {
            var row = exampleTop + 2 + i;
            sheet.Cell(row, 1).Value = examples[i].Date;
            sheet.Cell(row, 1).Style.NumberFormat.Format = italian ? "dd/mm/yyyy" : "yyyy-mm-dd";
            sheet.Cell(row, 2).Value = examples[i].Type;
            sheet.Cell(row, 3).Value = examples[i].Description;
            sheet.Cell(row, 4).Value = examples[i].Amount;
            sheet.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
            sheet.Cell(row, 5).Value = examples[i].Category;
            sheet.Cell(row, 6).Value = examples[i].OneOff;
        }

        sheet.Column(1).Width = 16;
        sheet.Column(2).Width = 16;
        sheet.Column(3).Width = 100;
        sheet.Column(4).Width = 12;
        sheet.Column(5).Width = 20;
        sheet.Column(6).Width = 12;
    }
}
