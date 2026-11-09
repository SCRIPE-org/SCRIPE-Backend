using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class DropLegacySalesTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "LeadActivities", schema: "entitlements");

            migrationBuilder.DropTable(name: "LeadCommunicationLogs", schema: "entitlements");

            migrationBuilder.DropTable(name: "PlatformLeads", schema: "entitlements");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlatformLeads",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentLeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedToAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    BusinessType = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    CompanyName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ContactName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ConvertedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConvertedToTenantId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EditionKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Email = table.Column<string>(
                        type: "nvarchar(320)",
                        maxLength: 320,
                        nullable: false
                    ),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    Message = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    Phone = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    PrimaryPriority = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Source = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    TeamSize = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformLeads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformLeads_PlatformLeads_ParentLeadId",
                        column: x => x.ParentLeadId,
                        principalSchema: "entitlements",
                        principalTable: "PlatformLeads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LeadActivities",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorAdminId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ActorName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    FromStatus = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Summary = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ToStatus = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<int>(type: "int", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadActivities_PlatformLeads_LeadId",
                        column: x => x.LeadId,
                        principalSchema: "entitlements",
                        principalTable: "PlatformLeads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LeadCommunicationLogs",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BodyHtml = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 100000,
                        nullable: false
                    ),
                    BodyText = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 8000,
                        nullable: false
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RecipientEmail = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RecipientName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SenderRole = table.Column<int>(type: "int", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SentByAdminName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Subject = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    TemplateKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadCommunicationLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadCommunicationLogs_PlatformLeads_LeadId",
                        column: x => x.LeadId,
                        principalSchema: "entitlements",
                        principalTable: "PlatformLeads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadActivities_LeadId_OccurredAt",
                schema: "entitlements",
                table: "LeadActivities",
                columns: new[] { "LeadId", "OccurredAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_LeadId",
                schema: "entitlements",
                table: "LeadCommunicationLogs",
                column: "LeadId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_SentAt",
                schema: "entitlements",
                table: "LeadCommunicationLogs",
                column: "SentAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_SentByAdminId",
                schema: "entitlements",
                table: "LeadCommunicationLogs",
                column: "SentByAdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_Email",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "Email"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_Email_CompanyName_RequestedAt",
                schema: "entitlements",
                table: "PlatformLeads",
                columns: new[] { "Email", "CompanyName", "RequestedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_ParentLeadId",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "ParentLeadId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_RequestedAt",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "RequestedAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_Status",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "Status"
            );
        }
    }
}
