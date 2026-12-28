using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoneyTracker.Data.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class AddForecastOccurrenceUniqueIndexAndRefreshTokenConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Remove duplicates possibly created by concurrent synchronizations before the unique index existed.
            // For each (definition, type, date) keep the occurrence referenced by a payment/income,
            // otherwise the one already validated (confirmed/skipped), otherwise the oldest.
            // Referenced duplicates are never deleted.
            migrationBuilder.Sql("""
                WITH Ranked AS (
                    SELECT o.Id,
                           ROW_NUMBER() OVER (
                               PARTITION BY o.ForecastDefinitionId, o.IsIncome, o.ExpectedDate
                               ORDER BY
                                   CASE WHEN EXISTS (SELECT 1 FROM Payments p WHERE p.ForecastOccurrenceId = o.Id)
                                          OR EXISTS (SELECT 1 FROM Incomes i WHERE i.ForecastOccurrenceId = o.Id)
                                        THEN 0 ELSE 1 END,
                                   CASE WHEN o.ForecastOccurrenceStatusId IN ('00000000-0000-0000-0000-000000000102', '00000000-0000-0000-0000-000000000103')
                                        THEN 0 ELSE 1 END,
                                   o.CreatedAt,
                                   o.Id) AS RowNumber
                    FROM ForecastOccurrences o
                )
                DELETE o
                FROM ForecastOccurrences o
                INNER JOIN Ranked r ON r.Id = o.Id
                WHERE r.RowNumber > 1
                  AND NOT EXISTS (SELECT 1 FROM Payments p WHERE p.ForecastOccurrenceId = o.Id)
                  AND NOT EXISTS (SELECT 1 FROM Incomes i WHERE i.ForecastOccurrenceId = o.Id);
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastOccurrences_ForecastDefinitionId_IsIncome_ExpectedDate",
                table: "ForecastOccurrences",
                columns: new[] { "ForecastDefinitionId", "IsIncome", "ExpectedDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ForecastOccurrences_ForecastDefinitionId_IsIncome_ExpectedDate",
                table: "ForecastOccurrences");
        }
    }
}
