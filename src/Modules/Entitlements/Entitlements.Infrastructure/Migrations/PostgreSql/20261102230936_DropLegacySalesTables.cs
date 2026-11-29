using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class DropLegacySalesTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "lead_activities", schema: "entitlements");

            migrationBuilder.DropTable(name: "lead_communication_logs", schema: "entitlements");

            migrationBuilder.DropTable(name: "platform_leads", schema: "entitlements");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "platform_leads",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assigned_to_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    business_type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    company_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    contact_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    converted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    converted_to_tenant_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    edition_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    email = table.Column<string>(
                        type: "character varying(320)",
                        maxLength: 320,
                        nullable: false
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    message = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    phone = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    primary_priority = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    requested_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    source = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    team_size = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_leads", x => x.id);
                    table.ForeignKey(
                        name: "FK_platform_leads_platform_leads_parent_lead_id",
                        column: x => x.parent_lead_id,
                        principalSchema: "entitlements",
                        principalTable: "platform_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "lead_activities",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_admin_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    actor_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    from_status = table.Column<int>(type: "integer", nullable: true),
                    note = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    occurred_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    summary = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    to_status = table.Column<int>(type: "integer", nullable: true),
                    type = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lead_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_lead_activities_platform_leads_lead_id",
                        column: x => x.lead_id,
                        principalSchema: "entitlements",
                        principalTable: "platform_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "lead_communication_logs",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body_html = table.Column<string>(
                        type: "character varying(100000)",
                        maxLength: 100000,
                        nullable: false
                    ),
                    body_text = table.Column<string>(
                        type: "character varying(8000)",
                        maxLength: 8000,
                        nullable: false
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    error_message = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    recipient_email = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    recipient_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    sender_role = table.Column<int>(type: "integer", nullable: false),
                    sent_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    sent_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sent_by_admin_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    subject = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    template_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lead_communication_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_lead_communication_logs_platform_leads_lead_id",
                        column: x => x.lead_id,
                        principalSchema: "entitlements",
                        principalTable: "platform_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_activities_lead_id_occurred_at",
                schema: "entitlements",
                table: "lead_activities",
                columns: new[] { "lead_id", "occurred_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_communication_logs_lead_id",
                schema: "entitlements",
                table: "lead_communication_logs",
                column: "lead_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_communication_logs_sent_at",
                schema: "entitlements",
                table: "lead_communication_logs",
                column: "sent_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_communication_logs_sent_by_admin_id",
                schema: "entitlements",
                table: "lead_communication_logs",
                column: "sent_by_admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_email",
                schema: "entitlements",
                table: "platform_leads",
                column: "email"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_email_company_name_requested_at",
                schema: "entitlements",
                table: "platform_leads",
                columns: new[] { "email", "company_name", "requested_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_parent_lead_id",
                schema: "entitlements",
                table: "platform_leads",
                column: "parent_lead_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_requested_at",
                schema: "entitlements",
                table: "platform_leads",
                column: "requested_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_status",
                schema: "entitlements",
                table: "platform_leads",
                column: "status"
            );
        }
    }
}
