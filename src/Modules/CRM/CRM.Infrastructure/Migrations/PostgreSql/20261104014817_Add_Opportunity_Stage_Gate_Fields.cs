using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Add_Opportunity_Stage_Gate_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "primary_contact_role",
                schema: "crm",
                table: "crm_opportunities",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "solution_fit_confirmed",
                schema: "crm",
                table: "crm_opportunities",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateTable(
                name: "crm_sales_activities",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: true),
                    activity_kind = table.Column<int>(type: "integer", nullable: false),
                    summary = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    body_text = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    metadata_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    work_item_ref_id = table.Column<Guid>(type: "uuid", nullable: true),
                    communication_ref_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contains_pii = table.Column<bool>(type: "boolean", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_display_snapshot = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    occurred_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_sales_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_account_party_refs_account_id",
                        column: x => x.account_id,
                        principalSchema: "crm",
                        principalTable: "crm_account_party_refs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_leads_lead_id",
                        column: x => x.lead_id,
                        principalSchema: "crm",
                        principalTable: "crm_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_opportunities_opportunity_id",
                        column: x => x.opportunity_id,
                        principalSchema: "crm",
                        principalTable: "crm_opportunities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_account_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "account_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_lead_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "lead_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_opportunity_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "opportunity_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_account_id",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "account_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_lead_id",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "lead_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_occurred_at_utc",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "occurred_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_opportunity_id",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "opportunity_id" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_sales_activities", schema: "crm");

            migrationBuilder.DropColumn(
                name: "primary_contact_role",
                schema: "crm",
                table: "crm_opportunities"
            );

            migrationBuilder.DropColumn(
                name: "solution_fit_confirmed",
                schema: "crm",
                table: "crm_opportunities"
            );
        }
    }
}
