using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPersonalAccessTokenRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS"
            );
        }
    }
}
