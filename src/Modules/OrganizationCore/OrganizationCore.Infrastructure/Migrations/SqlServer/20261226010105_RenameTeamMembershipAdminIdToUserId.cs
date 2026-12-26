using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RenameTeamMembershipAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AdminId",
                schema: "organizationcore",
                table: "TeamMemberships",
                newName: "UserId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                table: "TeamMemberships",
                newName: "IX_ORG_TM_TEN_USR_ACT",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_TeamMemberships_TenantId_AdminId",
                table: "TeamMemberships",
                newName: "IX_TeamMemberships_TenantId_UserId",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_TeamMemberships_TenantId_TeamId_AdminId",
                table: "TeamMemberships",
                newName: "IX_TeamMemberships_TenantId_TeamId_UserId",
                schema: "organizationcore"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_TeamMemberships_TenantId_TeamId_UserId",
                table: "TeamMemberships",
                newName: "IX_TeamMemberships_TenantId_TeamId_AdminId",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_TeamMemberships_TenantId_UserId",
                table: "TeamMemberships",
                newName: "IX_TeamMemberships_TenantId_AdminId",
                schema: "organizationcore"
            );
            migrationBuilder.RenameIndex(
                name: "IX_ORG_TM_TEN_USR_ACT",
                table: "TeamMemberships",
                newName: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "organizationcore"
            );

            migrationBuilder.RenameColumn(
                name: "UserId",
                schema: "organizationcore",
                table: "TeamMemberships",
                newName: "AdminId"
            );
        }
    }
}
