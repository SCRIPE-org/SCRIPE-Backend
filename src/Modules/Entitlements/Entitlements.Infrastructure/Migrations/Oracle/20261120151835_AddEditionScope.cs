using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddEditionScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SCOPE",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Commercial"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITIONS_SCOPE",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                column: "SCOPE"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EDITIONS_SCOPE",
                schema: "ENTITLEMENTS",
                table: "EDITIONS"
            );

            migrationBuilder.DropColumn(name: "SCOPE", schema: "ENTITLEMENTS", table: "EDITIONS");
        }
    }
}
