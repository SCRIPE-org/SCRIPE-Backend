using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddEditionScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "scope",
                schema: "entitlements",
                table: "editions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Commercial"
            );

            migrationBuilder.CreateIndex(
                name: "IX_editions_scope",
                schema: "entitlements",
                table: "editions",
                column: "scope"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_editions_scope",
                schema: "entitlements",
                table: "editions"
            );

            migrationBuilder.DropColumn(name: "scope", schema: "entitlements", table: "editions");
        }
    }
}
