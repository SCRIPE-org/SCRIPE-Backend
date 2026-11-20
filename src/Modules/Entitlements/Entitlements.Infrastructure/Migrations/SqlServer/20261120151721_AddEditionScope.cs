using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddEditionScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Scope",
                schema: "entitlements",
                table: "Editions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Commercial"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Editions_Scope",
                schema: "entitlements",
                table: "Editions",
                column: "Scope"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Editions_Scope",
                schema: "entitlements",
                table: "Editions"
            );

            migrationBuilder.DropColumn(name: "Scope", schema: "entitlements", table: "Editions");
        }
    }
}
