using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the FixUpdates type.
    /// </summary>
    public partial class FixUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_LeadId",
                table: "LeadCommunicationLogs");

            migrationBuilder.RenameColumn(
                name: "Subject",
                table: "LeadCommunicationLogs",
                newName: "subject");

            migrationBuilder.RenameColumn(
                name: "Status",
                table: "LeadCommunicationLogs",
                newName: "status");

            migrationBuilder.RenameColumn(
                name: "Notes",
                table: "LeadCommunicationLogs",
                newName: "notes");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "LeadCommunicationLogs",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "TemplateKey",
                table: "LeadCommunicationLogs",
                newName: "template_key");

            migrationBuilder.RenameColumn(
                name: "SentByAdminName",
                table: "LeadCommunicationLogs",
                newName: "sent_by_admin_name");

            migrationBuilder.RenameColumn(
                name: "SentByAdminId",
                table: "LeadCommunicationLogs",
                newName: "sent_by_admin_id");

            migrationBuilder.RenameColumn(
                name: "SentAt",
                table: "LeadCommunicationLogs",
                newName: "sent_at");

            migrationBuilder.RenameColumn(
                name: "SenderRole",
                table: "LeadCommunicationLogs",
                newName: "sender_role");

            migrationBuilder.RenameColumn(
                name: "RecipientName",
                table: "LeadCommunicationLogs",
                newName: "recipient_name");

            migrationBuilder.RenameColumn(
                name: "RecipientEmail",
                table: "LeadCommunicationLogs",
                newName: "recipient_email");

            migrationBuilder.RenameColumn(
                name: "ModifiedBy",
                table: "LeadCommunicationLogs",
                newName: "modified_by");

            migrationBuilder.RenameColumn(
                name: "ModifiedAt",
                table: "LeadCommunicationLogs",
                newName: "modified_at");

            migrationBuilder.RenameColumn(
                name: "LeadId",
                table: "LeadCommunicationLogs",
                newName: "lead_id");

            migrationBuilder.RenameColumn(
                name: "IsDeleted",
                table: "LeadCommunicationLogs",
                newName: "is_deleted");

            migrationBuilder.RenameColumn(
                name: "IsActive",
                table: "LeadCommunicationLogs",
                newName: "is_active");

            migrationBuilder.RenameColumn(
                name: "ErrorMessage",
                table: "LeadCommunicationLogs",
                newName: "error_message");

            migrationBuilder.RenameColumn(
                name: "DeletedBy",
                table: "LeadCommunicationLogs",
                newName: "deleted_by");

            migrationBuilder.RenameColumn(
                name: "DeletedAt",
                table: "LeadCommunicationLogs",
                newName: "deleted_at");

            migrationBuilder.RenameColumn(
                name: "CreatedBy",
                table: "LeadCommunicationLogs",
                newName: "created_by");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "LeadCommunicationLogs",
                newName: "created_at");

            migrationBuilder.RenameColumn(
                name: "BodyText",
                table: "LeadCommunicationLogs",
                newName: "body_text");

            migrationBuilder.RenameColumn(
                name: "BodyHtml",
                table: "LeadCommunicationLogs",
                newName: "body_html");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_SentByAdminId",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_sent_by_admin_id");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_SentAt",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_sent_at");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_LeadId",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_lead_id");

            migrationBuilder.CreateTable(
                name: "RecurringBillingAttempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    gateway = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    billing_period_end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    gateway_order_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    gateway_transaction_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    charge_started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_reconciled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringBillingAttempts", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_gateway_order_id",
                table: "RecurringBillingAttempts",
                column: "gateway_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_gateway_status_charge_started_at",
                table: "RecurringBillingAttempts",
                columns: new[] { "gateway", "status", "charge_started_at" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_gateway_transaction_id",
                table: "RecurringBillingAttempts",
                column: "gateway_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_idempotency_key",
                table: "RecurringBillingAttempts",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_is_deleted",
                table: "RecurringBillingAttempts",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_subscription_id_billing_period_end~",
                table: "RecurringBillingAttempts",
                columns: new[] { "subscription_id", "billing_period_end_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_tenant_id",
                table: "RecurringBillingAttempts",
                column: "tenant_id");

            migrationBuilder.AddForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_lead_id",
                table: "LeadCommunicationLogs",
                column: "lead_id",
                principalTable: "PlatformLeads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_lead_id",
                table: "LeadCommunicationLogs");

            migrationBuilder.DropTable(
                name: "RecurringBillingAttempts");

            migrationBuilder.RenameColumn(
                name: "subject",
                table: "LeadCommunicationLogs",
                newName: "Subject");

            migrationBuilder.RenameColumn(
                name: "status",
                table: "LeadCommunicationLogs",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "notes",
                table: "LeadCommunicationLogs",
                newName: "Notes");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "LeadCommunicationLogs",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "template_key",
                table: "LeadCommunicationLogs",
                newName: "TemplateKey");

            migrationBuilder.RenameColumn(
                name: "sent_by_admin_name",
                table: "LeadCommunicationLogs",
                newName: "SentByAdminName");

            migrationBuilder.RenameColumn(
                name: "sent_by_admin_id",
                table: "LeadCommunicationLogs",
                newName: "SentByAdminId");

            migrationBuilder.RenameColumn(
                name: "sent_at",
                table: "LeadCommunicationLogs",
                newName: "SentAt");

            migrationBuilder.RenameColumn(
                name: "sender_role",
                table: "LeadCommunicationLogs",
                newName: "SenderRole");

            migrationBuilder.RenameColumn(
                name: "recipient_name",
                table: "LeadCommunicationLogs",
                newName: "RecipientName");

            migrationBuilder.RenameColumn(
                name: "recipient_email",
                table: "LeadCommunicationLogs",
                newName: "RecipientEmail");

            migrationBuilder.RenameColumn(
                name: "modified_by",
                table: "LeadCommunicationLogs",
                newName: "ModifiedBy");

            migrationBuilder.RenameColumn(
                name: "modified_at",
                table: "LeadCommunicationLogs",
                newName: "ModifiedAt");

            migrationBuilder.RenameColumn(
                name: "lead_id",
                table: "LeadCommunicationLogs",
                newName: "LeadId");

            migrationBuilder.RenameColumn(
                name: "is_deleted",
                table: "LeadCommunicationLogs",
                newName: "IsDeleted");

            migrationBuilder.RenameColumn(
                name: "is_active",
                table: "LeadCommunicationLogs",
                newName: "IsActive");

            migrationBuilder.RenameColumn(
                name: "error_message",
                table: "LeadCommunicationLogs",
                newName: "ErrorMessage");

            migrationBuilder.RenameColumn(
                name: "deleted_by",
                table: "LeadCommunicationLogs",
                newName: "DeletedBy");

            migrationBuilder.RenameColumn(
                name: "deleted_at",
                table: "LeadCommunicationLogs",
                newName: "DeletedAt");

            migrationBuilder.RenameColumn(
                name: "created_by",
                table: "LeadCommunicationLogs",
                newName: "CreatedBy");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "LeadCommunicationLogs",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "body_text",
                table: "LeadCommunicationLogs",
                newName: "BodyText");

            migrationBuilder.RenameColumn(
                name: "body_html",
                table: "LeadCommunicationLogs",
                newName: "BodyHtml");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_sent_by_admin_id",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_SentByAdminId");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_sent_at",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_SentAt");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_lead_id",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_LeadId");

            migrationBuilder.AddForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_LeadId",
                table: "LeadCommunicationLogs",
                column: "LeadId",
                principalTable: "PlatformLeads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
