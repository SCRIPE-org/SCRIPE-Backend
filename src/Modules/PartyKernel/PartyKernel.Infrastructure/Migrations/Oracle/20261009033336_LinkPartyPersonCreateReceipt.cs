using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class LinkPartyPersonCreateReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_PARTY_PERSON_CREATE_RECEIPTS_PARTY_ID",
                table: "PARTY_PERSON_CREATE_RECEIPTS",
                column: "PARTY_ID",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PARTY_PERSON_CREATE_RECEIPTS_PARTIES_PARTY_ID",
                table: "PARTY_PERSON_CREATE_RECEIPTS",
                column: "PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PARTY_PERSON_CREATE_RECEIPTS_PARTIES_PARTY_ID",
                table: "PARTY_PERSON_CREATE_RECEIPTS");

            migrationBuilder.DropIndex(
                name: "IX_PARTY_PERSON_CREATE_RECEIPTS_PARTY_ID",
                table: "PARTY_PERSON_CREATE_RECEIPTS");
        }
    }
}
