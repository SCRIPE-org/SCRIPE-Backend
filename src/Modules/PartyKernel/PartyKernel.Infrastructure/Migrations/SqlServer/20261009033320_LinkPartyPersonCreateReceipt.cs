using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class LinkPartyPersonCreateReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_PartyPersonCreateReceipts_PartyId",
                table: "PartyPersonCreateReceipts",
                column: "PartyId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyPersonCreateReceipts_Parties_PartyId",
                table: "PartyPersonCreateReceipts",
                column: "PartyId",
                principalTable: "Parties",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PartyPersonCreateReceipts_Parties_PartyId",
                table: "PartyPersonCreateReceipts");

            migrationBuilder.DropIndex(
                name: "IX_PartyPersonCreateReceipts_PartyId",
                table: "PartyPersonCreateReceipts");
        }
    }
}
