using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTeamMembershipActiveIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "ADMIN_ID", "IS_ACTIVE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ORG_TM_TEN_TM_ACT",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "TEAM_ID", "IS_ACTIVE" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS"
            );

            migrationBuilder.DropIndex(
                name: "IX_ORG_TM_TEN_TM_ACT",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS"
            );
        }
    }
}
