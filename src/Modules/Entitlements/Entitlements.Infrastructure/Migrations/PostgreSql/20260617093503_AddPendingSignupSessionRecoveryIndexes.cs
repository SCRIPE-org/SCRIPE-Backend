using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "IX_PendingSignupSessions_status_expires_at_is_deleted",
                table: "PendingSignupSessions",
                columns: new[] { "status", "expires_at", "is_deleted" });

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_status_modified_at_created_at",
                table: "PendingSignupSessions",
                columns: new[] { "status", "modified_at", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PendingSignupSessions_status_expires_at_is_deleted",
                table: "PendingSignupSessions");

            migrationBuilder.DropIndex(
                name: "IX_PendingSignupSessions_status_modified_at_created_at",
                table: "PendingSignupSessions");
        }
    }
}
