using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoneyTracker.Data.EntityFramework.Migrations;

/// <inheritdoc />
public partial class AddRefreshTokenPersistence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsPersistent",
            table: "UserRefreshTokens",
            type: "bit",
            nullable: false,
            // Tokens issued before this column existed were all long-lived "remembered" sessions.
            defaultValue: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsPersistent",
            table: "UserRefreshTokens");
    }
}
