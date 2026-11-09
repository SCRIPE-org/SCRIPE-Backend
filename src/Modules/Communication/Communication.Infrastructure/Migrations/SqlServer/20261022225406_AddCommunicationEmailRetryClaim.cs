using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddCommunicationEmailRetryClaim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RetryClaimedAt",
                schema: "communication",
                table: "SentEmailLogs",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommEmail_RetryLease",
                schema: "communication",
                table: "SentEmailLogs",
                columns: new[] { "Status", "RetryClaimedAt", "CreatedAt", "Id" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CommEmail_RetryLease",
                schema: "communication",
                table: "SentEmailLogs"
            );

            migrationBuilder.DropColumn(
                name: "RetryClaimedAt",
                schema: "communication",
                table: "SentEmailLogs"
            );
        }
    }
}
