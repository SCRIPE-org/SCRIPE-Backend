using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Add_Opportunity_Stage_Gate_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PRIMARY_CONTACT_ROLE",
                schema: "crm",
                table: "crm_opportunities",
                type: "VARCHAR2(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "SOLUTION_FIT_CONFIRMED",
                schema: "crm",
                table: "crm_opportunities",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateTable(
                name: "crm_sales_activities",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACTIVITY_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUMMARY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    BODY_TEXT = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    METADATA_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    WORK_ITEM_REF_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMUNICATION_REF_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTAINS_PII = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ACTOR_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACTOR_DISPLAY_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_sales_activities", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_account_party_refs_ACCOUNT_ID",
                        column: x => x.ACCOUNT_ID,
                        principalSchema: "crm",
                        principalTable: "crm_account_party_refs",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_leads_LEAD_ID",
                        column: x => x.LEAD_ID,
                        principalSchema: "crm",
                        principalTable: "crm_leads",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_opportunities_OPPORTUNITY_ID",
                        column: x => x.OPPORTUNITY_ID,
                        principalSchema: "crm",
                        principalTable: "crm_opportunities",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_ACCOUNT_ID",
                schema: "crm",
                table: "crm_sales_activities",
                column: "ACCOUNT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_LEAD_ID",
                schema: "crm",
                table: "crm_sales_activities",
                column: "LEAD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_OPPORTUNITY_ID",
                schema: "crm",
                table: "crm_sales_activities",
                column: "OPPORTUNITY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID",
                schema: "crm",
                table: "crm_sales_activities",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_ACCOUNT_ID",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "ACCOUNT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_LEAD_ID",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "LEAD_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_OCCURRED_AT_UTC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "OCCURRED_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_OPPORTUNITY_ID",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_sales_activities", schema: "crm");

            migrationBuilder.DropColumn(
                name: "PRIMARY_CONTACT_ROLE",
                schema: "crm",
                table: "crm_opportunities"
            );

            migrationBuilder.DropColumn(
                name: "SOLUTION_FIT_CONFIRMED",
                schema: "crm",
                table: "crm_opportunities"
            );
        }
    }
}
