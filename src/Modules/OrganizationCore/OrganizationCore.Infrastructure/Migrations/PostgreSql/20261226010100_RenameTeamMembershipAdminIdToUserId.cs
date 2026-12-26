using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RenameTeamMembershipAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "admin_id",
                schema: "organizationcore",
                table: "team_memberships",
                newName: "user_id"
            );

            migrationBuilder.RenameIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                table: "team_memberships",
                newName: "IX_ORG_TM_TEN_USR_ACT",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_team_memberships_tenant_id_admin_id",
                table: "team_memberships",
                newName: "IX_team_memberships_tenant_id_user_id",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_team_memberships_tenant_id_team_id_admin_id",
                table: "team_memberships",
                newName: "IX_team_memberships_tenant_id_team_id_user_id",
                schema: "organizationcore"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_team_memberships_tenant_id_team_id_user_id",
                table: "team_memberships",
                newName: "IX_team_memberships_tenant_id_team_id_admin_id",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_team_memberships_tenant_id_user_id",
                table: "team_memberships",
                newName: "IX_team_memberships_tenant_id_admin_id",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_ORG_TM_TEN_USR_ACT",
                table: "team_memberships",
                newName: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "organizationcore"
            );

            migrationBuilder.RenameColumn(
                name: "user_id",
                schema: "organizationcore",
                table: "team_memberships",
                newName: "admin_id"
            );
        }
    }
}
