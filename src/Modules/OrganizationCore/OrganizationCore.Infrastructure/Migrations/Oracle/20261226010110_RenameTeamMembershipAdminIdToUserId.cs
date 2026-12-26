using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RenameTeamMembershipAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                newName: "USER_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                table: "TEAM_MEMBERSHIPS",
                newName: "IX_ORG_TM_TEN_USR_ACT",
                schema: "ORGANIZATIONCORE"
            );
            migrationBuilder.RenameIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_ADMIN_ID",
                table: "TEAM_MEMBERSHIPS",
                newName: "IX_TEAM_MEMBERSHIPS_TENANT_ID_USER_ID",
                schema: "ORGANIZATIONCORE"
            );
            migrationBuilder.RenameIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID_ADMIN_ID",
                table: "TEAM_MEMBERSHIPS",
                newName: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID_USER_ID",
                schema: "ORGANIZATIONCORE"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID_USER_ID",
                table: "TEAM_MEMBERSHIPS",
                newName: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID_ADMIN_ID",
                schema: "ORGANIZATIONCORE"
            );
            migrationBuilder.RenameIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_USER_ID",
                table: "TEAM_MEMBERSHIPS",
                newName: "IX_TEAM_MEMBERSHIPS_TENANT_ID_ADMIN_ID",
                schema: "ORGANIZATIONCORE"
            );
            migrationBuilder.RenameIndex(
                name: "IX_ORG_TM_TEN_USR_ACT",
                table: "TEAM_MEMBERSHIPS",
                newName: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "ORGANIZATIONCORE"
            );

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                newName: "ADMIN_ID"
            );
        }
    }
}
