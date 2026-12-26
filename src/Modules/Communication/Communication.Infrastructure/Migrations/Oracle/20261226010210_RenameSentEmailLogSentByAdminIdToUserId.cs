using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RenameSentEmailLogSentByAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SENT_BY_ADMIN_ID",
                schema: "COMMUNICATION",
                table: "SENT_EMAIL_LOGS",
                newName: "SENT_BY_USER_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SENT_BY_USER_ID",
                schema: "COMMUNICATION",
                table: "SENT_EMAIL_LOGS",
                newName: "SENT_BY_ADMIN_ID"
            );
        }
    }
}
