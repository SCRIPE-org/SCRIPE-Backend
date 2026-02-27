using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateTheFeatureIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIREDFEATURE",
                schema: "CQRS",
                table: "PERMISSIONS",
                column: "REQUIREDFEATURE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PERMISSIONS_REQUIREDFEATURE",
                schema: "CQRS",
                table: "PERMISSIONS");
        }
    }
}
