using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.Oracle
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
                name: "FK_DeliveryAttempts_SENTEMAILLOGS_SENTEMAILLOGID",
                table: "DeliveryAttempts");

            migrationBuilder.DropForeignKey(
                name: "FK_MessageTemplateVersions_MessageTemplates_TEMPLATEID",
                table: "MessageTemplateVersions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SentSmsLogs",
                table: "SentSmsLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SENTEMAILLOGS",
                table: "SENTEMAILLOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MessageTemplateVersions",
                table: "MessageTemplateVersions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MessageTemplates",
                table: "MessageTemplates");

            migrationBuilder.DropIndex(
                name: "IX_MessageTemplates_KEY_LANGUAGE_TENANTID",
                table: "MessageTemplates");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DeliveryAttempts",
                table: "DeliveryAttempts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ChannelConfigurations",
                table: "ChannelConfigurations");

            migrationBuilder.RenameTable(
                name: "SentSmsLogs",
                newName: "SENT_SMS_LOGS");

            migrationBuilder.RenameTable(
                name: "SENTEMAILLOGS",
                newName: "SENT_EMAIL_LOGS");

            migrationBuilder.RenameTable(
                name: "MessageTemplateVersions",
                newName: "MESSAGE_TEMPLATE_VERSIONS");

            migrationBuilder.RenameTable(
                name: "MessageTemplates",
                newName: "MESSAGE_TEMPLATES");

            migrationBuilder.RenameTable(
                name: "DeliveryAttempts",
                newName: "DELIVERY_ATTEMPTS");

            migrationBuilder.RenameTable(
                name: "ChannelConfigurations",
                newName: "CHANNEL_CONFIGURATIONS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "SENT_SMS_LOGS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SENTAT",
                table: "SENT_SMS_LOGS",
                newName: "SENT_AT");

            migrationBuilder.RenameColumn(
                name: "PHONENUMBER",
                table: "SENT_SMS_LOGS",
                newName: "PHONE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SENT_SMS_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SENT_SMS_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SENT_SMS_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SENT_SMS_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAILUREREASON",
                table: "SENT_SMS_LOGS",
                newName: "FAILURE_REASON");

            migrationBuilder.RenameColumn(
                name: "DELIVERYSTATUS",
                table: "SENT_SMS_LOGS",
                newName: "DELIVERY_STATUS");

            migrationBuilder.RenameColumn(
                name: "DELIVEREDAT",
                table: "SENT_SMS_LOGS",
                newName: "DELIVERED_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SENT_SMS_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SENT_SMS_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SENT_SMS_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SENT_SMS_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CORRELATIONID",
                table: "SENT_SMS_LOGS",
                newName: "CORRELATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SentSmsLogs_TENANTID",
                table: "SENT_SMS_LOGS",
                newName: "IX_SENT_SMS_LOGS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SentSmsLogs_SENTAT",
                table: "SENT_SMS_LOGS",
                newName: "IX_SENT_SMS_LOGS_SENT_AT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "SENT_EMAIL_LOGS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TEMPLATEKEY",
                table: "SENT_EMAIL_LOGS",
                newName: "TEMPLATE_KEY");

            migrationBuilder.RenameColumn(
                name: "SENTBYADMINID",
                table: "SENT_EMAIL_LOGS",
                newName: "SENT_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "SENTAT",
                table: "SENT_EMAIL_LOGS",
                newName: "SENT_AT");

            migrationBuilder.RenameColumn(
                name: "SENDERROLE",
                table: "SENT_EMAIL_LOGS",
                newName: "SENDER_ROLE");

            migrationBuilder.RenameColumn(
                name: "SCHEDULEDAT",
                table: "SENT_EMAIL_LOGS",
                newName: "SCHEDULED_AT");

            migrationBuilder.RenameColumn(
                name: "RETRYCOUNT",
                table: "SENT_EMAIL_LOGS",
                newName: "RETRY_COUNT");

            migrationBuilder.RenameColumn(
                name: "RECIPIENTTYPE",
                table: "SENT_EMAIL_LOGS",
                newName: "RECIPIENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "RECIPIENTID",
                table: "SENT_EMAIL_LOGS",
                newName: "RECIPIENT_ID");

            migrationBuilder.RenameColumn(
                name: "ORIGINALEMAILID",
                table: "SENT_EMAIL_LOGS",
                newName: "ORIGINAL_EMAIL_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SENT_EMAIL_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SENT_EMAIL_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SENT_EMAIL_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SENT_EMAIL_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "SENT_EMAIL_LOGS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SENT_EMAIL_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SENT_EMAIL_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SENT_EMAIL_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SENT_EMAIL_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "VERSIONNUMBER",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "VERSION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "TEMPLATEID",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "TEMPLATE_ID");

            migrationBuilder.RenameColumn(
                name: "PUBLISHEDBY",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "PUBLISHED_BY");

            migrationBuilder.RenameColumn(
                name: "PUBLISHEDAT",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "PUBLISHED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISIMMUTABLE",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "IS_IMMUTABLE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BODYTEXT",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "BODY_TEXT");

            migrationBuilder.RenameColumn(
                name: "BODYHTML",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "BODY_HTML");

            migrationBuilder.RenameIndex(
                name: "IX_MessageTemplateVersions_TEMPLATEID",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "IX_MESSAGE_TEMPLATE_VERSIONS_TEMPLATE_ID");

            migrationBuilder.RenameColumn(
                name: "USAGECOUNT",
                table: "MESSAGE_TEMPLATES",
                newName: "USAGE_COUNT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "MESSAGE_TEMPLATES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PLACEHOLDERSCHEMA",
                table: "MESSAGE_TEMPLATES",
                newName: "PLACEHOLDER_SCHEMA");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MESSAGE_TEMPLATES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MESSAGE_TEMPLATES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTUSEDAT",
                table: "MESSAGE_TEMPLATES",
                newName: "LAST_USED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MESSAGE_TEMPLATES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MESSAGE_TEMPLATES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESIGNVARIABLES",
                table: "MESSAGE_TEMPLATES",
                newName: "DESIGN_VARIABLES");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MESSAGE_TEMPLATES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MESSAGE_TEMPLATES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MESSAGE_TEMPLATES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MESSAGE_TEMPLATES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "SENTEMAILLOGID",
                table: "DELIVERY_ATTEMPTS",
                newName: "SENT_EMAIL_LOG_ID");

            migrationBuilder.RenameColumn(
                name: "RESULTMESSAGE",
                table: "DELIVERY_ATTEMPTS",
                newName: "RESULT_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "RESULTCODE",
                table: "DELIVERY_ATTEMPTS",
                newName: "RESULT_CODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DELIVERY_ATTEMPTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DELIVERY_ATTEMPTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSUCCESSFUL",
                table: "DELIVERY_ATTEMPTS",
                newName: "IS_SUCCESSFUL");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DELIVERY_ATTEMPTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DELIVERY_ATTEMPTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DELIVERY_ATTEMPTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DELIVERY_ATTEMPTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DELIVERY_ATTEMPTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DELIVERY_ATTEMPTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPTNUMBER",
                table: "DELIVERY_ATTEMPTS",
                newName: "ATTEMPT_NUMBER");

            migrationBuilder.RenameColumn(
                name: "ATTEMPTEDAT",
                table: "DELIVERY_ATTEMPTS",
                newName: "ATTEMPTED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_DeliveryAttempts_SENTEMAILLOGID",
                table: "DELIVERY_ATTEMPTS",
                newName: "IX_DELIVERY_ATTEMPTS_SENT_EMAIL_LOG_ID");

            migrationBuilder.RenameColumn(
                name: "TESTSTATUS",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "TEST_STATUS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTTESTEDAT",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "LAST_TESTED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONFIGURATIONJSON",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "CONFIGURATION_JSON");

            migrationBuilder.RenameIndex(
                name: "IX_ChannelConfigurations_TENANTID_CHANNEL",
                table: "CHANNEL_CONFIGURATIONS",
                newName: "IX_CHANNEL_CONFIGURATIONS_TENANT_ID_CHANNEL");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SENT_SMS_LOGS",
                table: "SENT_SMS_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SENT_EMAIL_LOGS",
                table: "SENT_EMAIL_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MESSAGE_TEMPLATE_VERSIONS",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MESSAGE_TEMPLATES",
                table: "MESSAGE_TEMPLATES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DELIVERY_ATTEMPTS",
                table: "DELIVERY_ATTEMPTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CHANNEL_CONFIGURATIONS",
                table: "CHANNEL_CONFIGURATIONS",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_MESSAGE_TEMPLATES_KEY_LANGUAGE_TENANT_ID",
                table: "MESSAGE_TEMPLATES",
                columns: new[] { "KEY", "LANGUAGE", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_DELIVERY_ATTEMPTS_SENT_EMAIL_LOGS_SENT_EMAIL_LOG_ID",
                table: "DELIVERY_ATTEMPTS",
                column: "SENT_EMAIL_LOG_ID",
                principalTable: "SENT_EMAIL_LOGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MESSAGE_TEMPLATE_VERSIONS_MESSAGE_TEMPLATES_TEMPLATE_ID",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                column: "TEMPLATE_ID",
                principalTable: "MESSAGE_TEMPLATES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DELIVERY_ATTEMPTS_SENT_EMAIL_LOGS_SENT_EMAIL_LOG_ID",
                table: "DELIVERY_ATTEMPTS");

            migrationBuilder.DropForeignKey(
                name: "FK_MESSAGE_TEMPLATE_VERSIONS_MESSAGE_TEMPLATES_TEMPLATE_ID",
                table: "MESSAGE_TEMPLATE_VERSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SENT_SMS_LOGS",
                table: "SENT_SMS_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SENT_EMAIL_LOGS",
                table: "SENT_EMAIL_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MESSAGE_TEMPLATES",
                table: "MESSAGE_TEMPLATES");

            migrationBuilder.DropIndex(
                name: "IX_MESSAGE_TEMPLATES_KEY_LANGUAGE_TENANT_ID",
                table: "MESSAGE_TEMPLATES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MESSAGE_TEMPLATE_VERSIONS",
                table: "MESSAGE_TEMPLATE_VERSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DELIVERY_ATTEMPTS",
                table: "DELIVERY_ATTEMPTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CHANNEL_CONFIGURATIONS",
                table: "CHANNEL_CONFIGURATIONS");

            migrationBuilder.RenameTable(
                name: "SENT_SMS_LOGS",
                newName: "SentSmsLogs");

            migrationBuilder.RenameTable(
                name: "SENT_EMAIL_LOGS",
                newName: "SENTEMAILLOGS");

            migrationBuilder.RenameTable(
                name: "MESSAGE_TEMPLATES",
                newName: "MessageTemplates");

            migrationBuilder.RenameTable(
                name: "MESSAGE_TEMPLATE_VERSIONS",
                newName: "MessageTemplateVersions");

            migrationBuilder.RenameTable(
                name: "DELIVERY_ATTEMPTS",
                newName: "DeliveryAttempts");

            migrationBuilder.RenameTable(
                name: "CHANNEL_CONFIGURATIONS",
                newName: "ChannelConfigurations");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "SentSmsLogs",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SENT_AT",
                table: "SentSmsLogs",
                newName: "SENTAT");

            migrationBuilder.RenameColumn(
                name: "PHONE_NUMBER",
                table: "SentSmsLogs",
                newName: "PHONENUMBER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SentSmsLogs",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SentSmsLogs",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SentSmsLogs",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SentSmsLogs",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAILURE_REASON",
                table: "SentSmsLogs",
                newName: "FAILUREREASON");

            migrationBuilder.RenameColumn(
                name: "DELIVERY_STATUS",
                table: "SentSmsLogs",
                newName: "DELIVERYSTATUS");

            migrationBuilder.RenameColumn(
                name: "DELIVERED_AT",
                table: "SentSmsLogs",
                newName: "DELIVEREDAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SentSmsLogs",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SentSmsLogs",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SentSmsLogs",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SentSmsLogs",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CORRELATION_ID",
                table: "SentSmsLogs",
                newName: "CORRELATIONID");

            migrationBuilder.RenameIndex(
                name: "IX_SENT_SMS_LOGS_TENANT_ID",
                table: "SentSmsLogs",
                newName: "IX_SentSmsLogs_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_SENT_SMS_LOGS_SENT_AT",
                table: "SentSmsLogs",
                newName: "IX_SentSmsLogs_SENTAT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "SENTEMAILLOGS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "TEMPLATE_KEY",
                table: "SENTEMAILLOGS",
                newName: "TEMPLATEKEY");

            migrationBuilder.RenameColumn(
                name: "SENT_BY_ADMIN_ID",
                table: "SENTEMAILLOGS",
                newName: "SENTBYADMINID");

            migrationBuilder.RenameColumn(
                name: "SENT_AT",
                table: "SENTEMAILLOGS",
                newName: "SENTAT");

            migrationBuilder.RenameColumn(
                name: "SENDER_ROLE",
                table: "SENTEMAILLOGS",
                newName: "SENDERROLE");

            migrationBuilder.RenameColumn(
                name: "SCHEDULED_AT",
                table: "SENTEMAILLOGS",
                newName: "SCHEDULEDAT");

            migrationBuilder.RenameColumn(
                name: "RETRY_COUNT",
                table: "SENTEMAILLOGS",
                newName: "RETRYCOUNT");

            migrationBuilder.RenameColumn(
                name: "RECIPIENT_TYPE",
                table: "SENTEMAILLOGS",
                newName: "RECIPIENTTYPE");

            migrationBuilder.RenameColumn(
                name: "RECIPIENT_ID",
                table: "SENTEMAILLOGS",
                newName: "RECIPIENTID");

            migrationBuilder.RenameColumn(
                name: "ORIGINAL_EMAIL_ID",
                table: "SENTEMAILLOGS",
                newName: "ORIGINALEMAILID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SENTEMAILLOGS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SENTEMAILLOGS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SENTEMAILLOGS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SENTEMAILLOGS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "SENTEMAILLOGS",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SENTEMAILLOGS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SENTEMAILLOGS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SENTEMAILLOGS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SENTEMAILLOGS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "USAGE_COUNT",
                table: "MessageTemplates",
                newName: "USAGECOUNT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "MessageTemplates",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PLACEHOLDER_SCHEMA",
                table: "MessageTemplates",
                newName: "PLACEHOLDERSCHEMA");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "MessageTemplates",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "MessageTemplates",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_USED_AT",
                table: "MessageTemplates",
                newName: "LASTUSEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "MessageTemplates",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "MessageTemplates",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESIGN_VARIABLES",
                table: "MessageTemplates",
                newName: "DESIGNVARIABLES");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "MessageTemplates",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "MessageTemplates",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "MessageTemplates",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "MessageTemplates",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "VERSION_NUMBER",
                table: "MessageTemplateVersions",
                newName: "VERSIONNUMBER");

            migrationBuilder.RenameColumn(
                name: "TEMPLATE_ID",
                table: "MessageTemplateVersions",
                newName: "TEMPLATEID");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_BY",
                table: "MessageTemplateVersions",
                newName: "PUBLISHEDBY");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_AT",
                table: "MessageTemplateVersions",
                newName: "PUBLISHEDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "MessageTemplateVersions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "MessageTemplateVersions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_IMMUTABLE",
                table: "MessageTemplateVersions",
                newName: "ISIMMUTABLE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "MessageTemplateVersions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "MessageTemplateVersions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "MessageTemplateVersions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "MessageTemplateVersions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "MessageTemplateVersions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "MessageTemplateVersions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BODY_TEXT",
                table: "MessageTemplateVersions",
                newName: "BODYTEXT");

            migrationBuilder.RenameColumn(
                name: "BODY_HTML",
                table: "MessageTemplateVersions",
                newName: "BODYHTML");

            migrationBuilder.RenameIndex(
                name: "IX_MESSAGE_TEMPLATE_VERSIONS_TEMPLATE_ID",
                table: "MessageTemplateVersions",
                newName: "IX_MessageTemplateVersions_TEMPLATEID");

            migrationBuilder.RenameColumn(
                name: "SENT_EMAIL_LOG_ID",
                table: "DeliveryAttempts",
                newName: "SENTEMAILLOGID");

            migrationBuilder.RenameColumn(
                name: "RESULT_MESSAGE",
                table: "DeliveryAttempts",
                newName: "RESULTMESSAGE");

            migrationBuilder.RenameColumn(
                name: "RESULT_CODE",
                table: "DeliveryAttempts",
                newName: "RESULTCODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DeliveryAttempts",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DeliveryAttempts",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SUCCESSFUL",
                table: "DeliveryAttempts",
                newName: "ISSUCCESSFUL");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DeliveryAttempts",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DeliveryAttempts",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DeliveryAttempts",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DeliveryAttempts",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DeliveryAttempts",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DeliveryAttempts",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPT_NUMBER",
                table: "DeliveryAttempts",
                newName: "ATTEMPTNUMBER");

            migrationBuilder.RenameColumn(
                name: "ATTEMPTED_AT",
                table: "DeliveryAttempts",
                newName: "ATTEMPTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_DELIVERY_ATTEMPTS_SENT_EMAIL_LOG_ID",
                table: "DeliveryAttempts",
                newName: "IX_DeliveryAttempts_SENTEMAILLOGID");

            migrationBuilder.RenameColumn(
                name: "TEST_STATUS",
                table: "ChannelConfigurations",
                newName: "TESTSTATUS");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ChannelConfigurations",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ChannelConfigurations",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ChannelConfigurations",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_TESTED_AT",
                table: "ChannelConfigurations",
                newName: "LASTTESTEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ChannelConfigurations",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ChannelConfigurations",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ChannelConfigurations",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ChannelConfigurations",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ChannelConfigurations",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ChannelConfigurations",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONFIGURATION_JSON",
                table: "ChannelConfigurations",
                newName: "CONFIGURATIONJSON");

            migrationBuilder.RenameIndex(
                name: "IX_CHANNEL_CONFIGURATIONS_TENANT_ID_CHANNEL",
                table: "ChannelConfigurations",
                newName: "IX_ChannelConfigurations_TENANTID_CHANNEL");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SentSmsLogs",
                table: "SentSmsLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SENTEMAILLOGS",
                table: "SENTEMAILLOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MessageTemplates",
                table: "MessageTemplates",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MessageTemplateVersions",
                table: "MessageTemplateVersions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeliveryAttempts",
                table: "DeliveryAttempts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ChannelConfigurations",
                table: "ChannelConfigurations",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_MessageTemplates_KEY_LANGUAGE_TENANTID",
                table: "MessageTemplates",
                columns: new[] { "KEY", "LANGUAGE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_DeliveryAttempts_SENTEMAILLOGS_SENTEMAILLOGID",
                table: "DeliveryAttempts",
                column: "SENTEMAILLOGID",
                principalTable: "SENTEMAILLOGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MessageTemplateVersions_MessageTemplates_TEMPLATEID",
                table: "MessageTemplateVersions",
                column: "TEMPLATEID",
                principalTable: "MessageTemplates",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
