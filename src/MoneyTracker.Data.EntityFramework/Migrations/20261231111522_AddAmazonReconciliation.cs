using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoneyTracker.Data.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class AddAmazonReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AmazonOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValue: new Guid("00000000-0000-0000-0000-000000000001")),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValue: new Guid("00000000-0000-0000-0000-000000000001"))
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AmazonOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AmazonOrders_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AmazonOrders_Users_ModifiedById",
                        column: x => x.ModifiedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AmazonCharges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmazonOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChargeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsIgnored = table.Column<bool>(type: "bit", nullable: false),
                    ReconciledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValue: new Guid("00000000-0000-0000-0000-000000000001")),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValue: new Guid("00000000-0000-0000-0000-000000000001"))
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AmazonCharges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AmazonCharges_AmazonOrders_AmazonOrderId",
                        column: x => x.AmazonOrderId,
                        principalTable: "AmazonOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AmazonCharges_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AmazonCharges_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AmazonCharges_Users_ModifiedById",
                        column: x => x.ModifiedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AmazonOrderItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmazonOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AmazonOrderItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AmazonOrderItems_AmazonOrders_AmazonOrderId",
                        column: x => x.AmazonOrderId,
                        principalTable: "AmazonOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AmazonCharges_AmazonOrderId_ChargeDate_Amount_Sequence",
                table: "AmazonCharges",
                columns: new[] { "AmazonOrderId", "ChargeDate", "Amount", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AmazonCharges_ChargeDate",
                table: "AmazonCharges",
                column: "ChargeDate");

            migrationBuilder.CreateIndex(
                name: "IX_AmazonCharges_CreatedById",
                table: "AmazonCharges",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_AmazonCharges_ModifiedById",
                table: "AmazonCharges",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_AmazonCharges_PaymentId",
                table: "AmazonCharges",
                column: "PaymentId",
                unique: true,
                filter: "[PaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AmazonOrderItems_AmazonOrderId",
                table: "AmazonOrderItems",
                column: "AmazonOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_AmazonOrders_CreatedById",
                table: "AmazonOrders",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_AmazonOrders_ModifiedById",
                table: "AmazonOrders",
                column: "ModifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_AmazonOrders_OrderNumber",
                table: "AmazonOrders",
                column: "OrderNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AmazonCharges");

            migrationBuilder.DropTable(
                name: "AmazonOrderItems");

            migrationBuilder.DropTable(
                name: "AmazonOrders");
        }
    }
}
