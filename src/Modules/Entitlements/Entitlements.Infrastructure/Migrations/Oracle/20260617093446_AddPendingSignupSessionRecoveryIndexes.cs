using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPendingSignupSessionRecoveryIndexes type.
    /// </summary>
    public partial class AddPendingSignupSessionRecoveryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_STATUS_EXPIRESAT_ISDELETED",
                table: "PendingSignupSessions",
                columns: new[] { "STATUS", "EXPIRESAT", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_STATUS_MODIFIEDAT_CREATEDAT",
                table: "PendingSignupSessions",
                columns: new[] { "STATUS", "MODIFIEDAT", "CREATEDAT" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PendingSignupSessions_STATUS_EXPIRESAT_ISDELETED",
                table: "PendingSignupSessions");

            migrationBuilder.DropIndex(
                name: "IX_PendingSignupSessions_STATUS_MODIFIEDAT_CREATEDAT",
                table: "PendingSignupSessions");
        }
    }
}
