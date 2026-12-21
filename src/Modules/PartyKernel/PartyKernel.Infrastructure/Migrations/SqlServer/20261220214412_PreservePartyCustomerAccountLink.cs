using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreservePartyCustomerAccountLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LinkedUserId",
                schema: "partykernel",
                table: "Parties",
                newName: "LinkedCustomerAccountId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LinkedCustomerAccountId",
                schema: "partykernel",
                table: "Parties",
                newName: "LinkedUserId"
            );
        }
    }
}
