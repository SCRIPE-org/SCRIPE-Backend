using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "communication");

            migrationBuilder.RenameTable(
                name: "sent_sms_logs",
                newName: "sent_sms_logs",
                newSchema: "communication");

            migrationBuilder.RenameTable(
                name: "sent_email_logs",
                newName: "sent_email_logs",
                newSchema: "communication");

            migrationBuilder.RenameTable(
                name: "message_templates",
                newName: "message_templates",
                newSchema: "communication");

            migrationBuilder.RenameTable(
                name: "message_template_versions",
                newName: "message_template_versions",
                newSchema: "communication");

            migrationBuilder.RenameTable(
                name: "delivery_attempts",
                newName: "delivery_attempts",
                newSchema: "communication");

            migrationBuilder.RenameTable(
                name: "channel_configurations",
                newName: "channel_configurations",
                newSchema: "communication");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "sent_sms_logs",
                schema: "communication",
                newName: "sent_sms_logs");

            migrationBuilder.RenameTable(
                name: "sent_email_logs",
                schema: "communication",
                newName: "sent_email_logs");

            migrationBuilder.RenameTable(
                name: "message_templates",
                schema: "communication",
                newName: "message_templates");

            migrationBuilder.RenameTable(
                name: "message_template_versions",
                schema: "communication",
                newName: "message_template_versions");

            migrationBuilder.RenameTable(
                name: "delivery_attempts",
                schema: "communication",
                newName: "delivery_attempts");

            migrationBuilder.RenameTable(
                name: "channel_configurations",
                schema: "communication",
                newName: "channel_configurations");
        }
    }
}
