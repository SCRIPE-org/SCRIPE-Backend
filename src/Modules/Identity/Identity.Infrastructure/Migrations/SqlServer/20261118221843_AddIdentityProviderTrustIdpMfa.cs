using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddIdentityProviderTrustIdpMfa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ClaimMappingJson",
                schema: "identity",
                table: "IdentityProviders",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "TrustIdpMfa",
                schema: "identity",
                table: "IdentityProviders",
                type: "bit",
                nullable: false,
                defaultValue: false
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TrustIdpMfa",
                schema: "identity",
                table: "IdentityProviders"
            );

            migrationBuilder.AlterColumn<string>(
                name: "ClaimMappingJson",
                schema: "identity",
                table: "IdentityProviders",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000,
                oldNullable: true
            );
        }
    }
}
