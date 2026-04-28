using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class FixMaxActiveSubscriptionsDefault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "MAXACTIVESUBSCRIPTIONS",
                table: "Editions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: -1,
                oldClrType: typeof(int),
                oldType: "NUMBER(10)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "MAXACTIVESUBSCRIPTIONS",
                table: "Editions",
                type: "NUMBER(10)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "NUMBER(10)",
                oldDefaultValue: -1);
        }
    }
}
