using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddCommunicationEmailRetryClaim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "retry_claimed_at",
                schema: "communication",
                table: "sent_email_logs",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommEmail_RetryLease",
                schema: "communication",
                table: "sent_email_logs",
                columns: new[] { "status", "retry_claimed_at", "created_at", "id" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CommEmail_RetryLease",
                schema: "communication",
                table: "sent_email_logs"
            );

            migrationBuilder.DropColumn(
                name: "retry_claimed_at",
                schema: "communication",
                table: "sent_email_logs"
            );
        }
    }
}
