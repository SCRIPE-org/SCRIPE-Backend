using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreservePartyCustomerAccountLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "linked_user_id",
                schema: "partykernel",
                table: "parties",
                newName: "linked_customer_account_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "linked_customer_account_id",
                schema: "partykernel",
                table: "parties",
                newName: "linked_user_id"
            );
        }
    }
}
