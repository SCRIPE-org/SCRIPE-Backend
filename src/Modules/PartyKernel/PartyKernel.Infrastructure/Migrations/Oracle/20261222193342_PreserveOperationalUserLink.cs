using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LINKED_ADMIN_ID",
                schema: "PARTYKERNEL",
                table: "PARTIES",
                newName: "LINKED_USER_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LINKED_USER_ID",
                schema: "PARTYKERNEL",
                table: "PARTIES",
                newName: "LINKED_ADMIN_ID");
        }
    }
}
