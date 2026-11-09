using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddCommunicationEmailRetryClaim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RETRY_CLAIMED_AT",
                schema: "COMMUNICATION",
                table: "SENT_EMAIL_LOGS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommEmail_RetryLease",
                schema: "COMMUNICATION",
                table: "SENT_EMAIL_LOGS",
                columns: new[] { "STATUS", "RETRY_CLAIMED_AT", "CREATED_AT", "ID" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CommEmail_RetryLease",
                schema: "COMMUNICATION",
                table: "SENT_EMAIL_LOGS"
            );

            migrationBuilder.DropColumn(
                name: "RETRY_CLAIMED_AT",
                schema: "COMMUNICATION",
                table: "SENT_EMAIL_LOGS"
            );
        }
    }
}
