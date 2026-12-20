using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTeamMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "team_memberships",
                schema: "organizationcore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_lead = table.Column<bool>(type: "boolean", nullable: false),
                    valid_from_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    valid_to_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    revoked_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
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
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_memberships", x => x.id);
                    table.ForeignKey(
                        name: "FK_team_memberships_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "organizationcore",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_team_memberships_is_deleted",
                schema: "organizationcore",
                table: "team_memberships",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_team_memberships_team_id",
                schema: "organizationcore",
                table: "team_memberships",
                column: "team_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_team_memberships_tenant_id_admin_id",
                schema: "organizationcore",
                table: "team_memberships",
                columns: new[] { "tenant_id", "admin_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_team_memberships_tenant_id_team_id",
                schema: "organizationcore",
                table: "team_memberships",
                columns: new[] { "tenant_id", "team_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_team_memberships_tenant_id_team_id_admin_id",
                schema: "organizationcore",
                table: "team_memberships",
                columns: new[] { "tenant_id", "team_id", "admin_id" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "team_memberships", schema: "organizationcore");
        }
    }
}
