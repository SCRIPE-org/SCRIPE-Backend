using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RenameSentEmailLogSentByAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "sent_by_admin_id",
                schema: "communication",
                table: "sent_email_logs",
                newName: "sent_by_user_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "sent_by_user_id",
                schema: "communication",
                table: "sent_email_logs",
                newName: "sent_by_admin_id"
            );
        }
    }
}
