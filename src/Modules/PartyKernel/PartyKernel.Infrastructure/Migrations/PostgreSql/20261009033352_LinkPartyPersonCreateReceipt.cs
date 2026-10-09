using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class LinkPartyPersonCreateReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_party_person_create_receipts_party_id",
                table: "party_person_create_receipts",
                column: "party_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_party_person_create_receipts_parties_party_id",
                table: "party_person_create_receipts",
                column: "party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_party_person_create_receipts_parties_party_id",
                table: "party_person_create_receipts");

            migrationBuilder.DropIndex(
                name: "IX_party_person_create_receipts_party_id",
                table: "party_person_create_receipts");
        }
    }
}
