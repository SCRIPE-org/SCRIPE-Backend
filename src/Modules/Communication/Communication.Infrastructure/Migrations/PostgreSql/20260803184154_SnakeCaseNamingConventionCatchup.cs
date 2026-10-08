using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DeliveryAttempts_sent_email_logs_sent_email_log_id",
                table: "DeliveryAttempts");

            migrationBuilder.DropForeignKey(
                name: "FK_MessageTemplateVersions_MessageTemplates_template_id",
                table: "MessageTemplateVersions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SentSmsLogs",
                table: "SentSmsLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MessageTemplateVersions",
                table: "MessageTemplateVersions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MessageTemplates",
                table: "MessageTemplates");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DeliveryAttempts",
                table: "DeliveryAttempts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ChannelConfigurations",
                table: "ChannelConfigurations");

            migrationBuilder.RenameTable(
                name: "SentSmsLogs",
                newName: "sent_sms_logs");

            migrationBuilder.RenameTable(
                name: "MessageTemplateVersions",
                newName: "message_template_versions");

            migrationBuilder.RenameTable(
                name: "MessageTemplates",
                newName: "message_templates");

            migrationBuilder.RenameTable(
                name: "DeliveryAttempts",
                newName: "delivery_attempts");

            migrationBuilder.RenameTable(
                name: "ChannelConfigurations",
                newName: "channel_configurations");

            migrationBuilder.RenameIndex(
                name: "IX_SentSmsLogs_tenant_id",
                table: "sent_sms_logs",
                newName: "IX_sent_sms_logs_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_SentSmsLogs_sent_at",
                table: "sent_sms_logs",
                newName: "IX_sent_sms_logs_sent_at");

            migrationBuilder.RenameIndex(
                name: "IX_MessageTemplateVersions_template_id",
                table: "message_template_versions",
                newName: "IX_message_template_versions_template_id");

            migrationBuilder.RenameIndex(
                name: "IX_MessageTemplates_key_language_tenant_id",
                table: "message_templates",
                newName: "IX_message_templates_key_language_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_DeliveryAttempts_sent_email_log_id",
                table: "delivery_attempts",
                newName: "IX_delivery_attempts_sent_email_log_id");

            migrationBuilder.RenameIndex(
                name: "IX_ChannelConfigurations_tenant_id_channel",
                table: "channel_configurations",
                newName: "IX_channel_configurations_tenant_id_channel");

            migrationBuilder.AddPrimaryKey(
                name: "PK_sent_sms_logs",
                table: "sent_sms_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_message_template_versions",
                table: "message_template_versions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_message_templates",
                table: "message_templates",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_delivery_attempts",
                table: "delivery_attempts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_channel_configurations",
                table: "channel_configurations",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_delivery_attempts_sent_email_logs_sent_email_log_id",
                table: "delivery_attempts",
                column: "sent_email_log_id",
                principalTable: "sent_email_logs",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_message_template_versions_message_templates_template_id",
                table: "message_template_versions",
                column: "template_id",
                principalTable: "message_templates",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_delivery_attempts_sent_email_logs_sent_email_log_id",
                table: "delivery_attempts");

            migrationBuilder.DropForeignKey(
                name: "FK_message_template_versions_message_templates_template_id",
                table: "message_template_versions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_sent_sms_logs",
                table: "sent_sms_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_message_templates",
                table: "message_templates");

            migrationBuilder.DropPrimaryKey(
                name: "PK_message_template_versions",
                table: "message_template_versions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_delivery_attempts",
                table: "delivery_attempts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_channel_configurations",
                table: "channel_configurations");

            migrationBuilder.RenameTable(
                name: "sent_sms_logs",
                newName: "SentSmsLogs");

            migrationBuilder.RenameTable(
                name: "message_templates",
                newName: "MessageTemplates");

            migrationBuilder.RenameTable(
                name: "message_template_versions",
                newName: "MessageTemplateVersions");

            migrationBuilder.RenameTable(
                name: "delivery_attempts",
                newName: "DeliveryAttempts");

            migrationBuilder.RenameTable(
                name: "channel_configurations",
                newName: "ChannelConfigurations");

            migrationBuilder.RenameIndex(
                name: "IX_sent_sms_logs_tenant_id",
                table: "SentSmsLogs",
                newName: "IX_SentSmsLogs_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_sent_sms_logs_sent_at",
                table: "SentSmsLogs",
                newName: "IX_SentSmsLogs_sent_at");

            migrationBuilder.RenameIndex(
                name: "IX_message_templates_key_language_tenant_id",
                table: "MessageTemplates",
                newName: "IX_MessageTemplates_key_language_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_message_template_versions_template_id",
                table: "MessageTemplateVersions",
                newName: "IX_MessageTemplateVersions_template_id");

            migrationBuilder.RenameIndex(
                name: "IX_delivery_attempts_sent_email_log_id",
                table: "DeliveryAttempts",
                newName: "IX_DeliveryAttempts_sent_email_log_id");

            migrationBuilder.RenameIndex(
                name: "IX_channel_configurations_tenant_id_channel",
                table: "ChannelConfigurations",
                newName: "IX_ChannelConfigurations_tenant_id_channel");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SentSmsLogs",
                table: "SentSmsLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MessageTemplates",
                table: "MessageTemplates",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MessageTemplateVersions",
                table: "MessageTemplateVersions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeliveryAttempts",
                table: "DeliveryAttempts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ChannelConfigurations",
                table: "ChannelConfigurations",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_DeliveryAttempts_sent_email_logs_sent_email_log_id",
                table: "DeliveryAttempts",
                column: "sent_email_log_id",
                principalTable: "sent_email_logs",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MessageTemplateVersions_MessageTemplates_template_id",
                table: "MessageTemplateVersions",
                column: "template_id",
                principalTable: "MessageTemplates",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
