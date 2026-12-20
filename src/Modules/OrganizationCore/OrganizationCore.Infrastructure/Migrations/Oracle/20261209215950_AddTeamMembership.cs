using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTeamMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TEAM_MEMBERSHIPS",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_LEAD = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VALID_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TEAM_MEMBERSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TEAM_MEMBERSHIPS_TEAMS_TEAM_ID",
                        column: x => x.TEAM_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "TEAMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_IS_DELETED",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TEAM_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                column: "TEAM_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_ADMIN_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "ADMIN_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "TEAM_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID_ADMIN_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "TEAM_ID", "ADMIN_ID" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TEAM_MEMBERSHIPS", schema: "ORGANIZATIONCORE");
        }
    }
}
