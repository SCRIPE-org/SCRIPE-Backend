using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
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
                name: "IX_PendingSignupSessions_Status_ExpiresAt_IsDeleted",
                table: "PendingSignupSessions",
                columns: new[] { "Status", "ExpiresAt", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_Status_ModifiedAt_CreatedAt",
                table: "PendingSignupSessions",
                columns: new[] { "Status", "ModifiedAt", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PendingSignupSessions_Status_ExpiresAt_IsDeleted",
                table: "PendingSignupSessions");

            migrationBuilder.DropIndex(
                name: "IX_PendingSignupSessions_Status_ModifiedAt_CreatedAt",
                table: "PendingSignupSessions");
        }
    }
}
