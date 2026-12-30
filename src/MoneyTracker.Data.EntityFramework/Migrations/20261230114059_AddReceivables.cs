using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoneyTracker.Data.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class AddReceivables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Receivables",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Counterparty = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpectedCloseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ClosedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValue: new Guid("00000000-0000-0000-0000-000000000001")),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValue: new Guid("00000000-0000-0000-0000-000000000001")),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Receivables", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Receivables_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Receivables_Users_ModifiedById",
                        column: x => x.ModifiedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Receivables_ClosedDate_ExpectedCloseDate",
                table: "Receivables",
                columns: new[] { "ClosedDate", "ExpectedCloseDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Receivables_CreatedById",
                table: "Receivables",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Receivables_DeletedAt",
                table: "Receivables",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Receivables_ModifiedById",
                table: "Receivables",
                column: "ModifiedById");

            // Receivables used to be an account type (RECV, id ...204): move those accounts
            // to the dedicated table and retire the type.
            migrationBuilder.Sql("""
                INSERT INTO [Receivables] ([Id], [Description], [Counterparty], [Amount], [StartDate], [ExpectedCloseDate], [ClosedDate],
                    [CreatedAt], [CreatedById], [ModifiedAt], [ModifiedById], [DeletedAt], [DeletedBy], [IsDeleted])
                SELECT [Id], [Name], [Name], [Balance], [BalanceDate], NULL, NULL,
                    [CreatedAt], [CreatedById], [ModifiedAt], [ModifiedById], [DeletedAt], [DeletedBy], [IsDeleted]
                FROM [Accounts]
                WHERE [AccountTypeId] = '00000000-0000-0000-0000-000000000204' AND [Balance] > 0;

                DELETE FROM [Accounts] WHERE [AccountTypeId] = '00000000-0000-0000-0000-000000000204';
                DELETE FROM [AccountTypes] WHERE [Id] = '00000000-0000-0000-0000-000000000204';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Receivables");
        }
    }
}
