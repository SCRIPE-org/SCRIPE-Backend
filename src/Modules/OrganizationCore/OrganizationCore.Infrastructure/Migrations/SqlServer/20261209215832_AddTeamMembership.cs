using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTeamMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TeamMemberships",
                schema: "organizationcore",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsLead = table.Column<bool>(type: "bit", nullable: false),
                    ValidFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ValidToUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamMemberships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeamMemberships_Teams_TeamId",
                        column: x => x.TeamId,
                        principalSchema: "organizationcore",
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_IsDeleted",
                schema: "organizationcore",
                table: "TeamMemberships",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_TeamId",
                schema: "organizationcore",
                table: "TeamMemberships",
                column: "TeamId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_TenantId_AdminId",
                schema: "organizationcore",
                table: "TeamMemberships",
                columns: new[] { "TenantId", "AdminId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_TenantId_TeamId",
                schema: "organizationcore",
                table: "TeamMemberships",
                columns: new[] { "TenantId", "TeamId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_TenantId_TeamId_AdminId",
                schema: "organizationcore",
                table: "TeamMemberships",
                columns: new[] { "TenantId", "TeamId", "AdminId" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TeamMemberships", schema: "organizationcore");
        }
    }
}
