using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RenameSentEmailLogSentByAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SentByAdminId",
                schema: "communication",
                table: "SentEmailLogs",
                newName: "SentByUserId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SentByUserId",
                schema: "communication",
                table: "SentEmailLogs",
                newName: "SentByAdminId"
            );
        }
    }
}
