using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Add_Opportunity_Stage_Gate_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PrimaryContactRole",
                schema: "crm",
                table: "crm_opportunities",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "SolutionFitConfirmed",
                schema: "crm",
                table: "crm_opportunities",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateTable(
                name: "crm_sales_activities",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActivityKind = table.Column<int>(type: "int", nullable: false),
                    Summary = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    BodyText = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    MetadataJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    WorkItemRefId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CommunicationRefId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ContainsPii = table.Column<bool>(type: "bit", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorDisplaySnapshot = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_sales_activities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_account_party_refs_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "crm",
                        principalTable: "crm_account_party_refs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_leads_LeadId",
                        column: x => x.LeadId,
                        principalSchema: "crm",
                        principalTable: "crm_leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalSchema: "crm",
                        principalTable: "crm_opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_AccountId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "AccountId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_LeadId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "LeadId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_OpportunityId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "OpportunityId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_AccountId",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "AccountId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_LeadId",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "LeadId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_OccurredAtUtc",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "OccurredAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_OpportunityId",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "OpportunityId" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_sales_activities", schema: "crm");

            migrationBuilder.DropColumn(
                name: "PrimaryContactRole",
                schema: "crm",
                table: "crm_opportunities"
            );

            migrationBuilder.DropColumn(
                name: "SolutionFitConfirmed",
                schema: "crm",
                table: "crm_opportunities"
            );
        }
    }
}
