using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "linked_admin_id",
                schema: "partykernel",
                table: "parties",
                newName: "linked_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "linked_user_id",
                schema: "partykernel",
                table: "parties",
                newName: "linked_admin_id");
        }
    }
}
