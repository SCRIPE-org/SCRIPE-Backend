using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTeamMembershipActiveIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "organizationcore",
                table: "team_memberships",
                columns: new[] { "tenant_id", "admin_id", "is_active" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ORG_TM_TEN_TM_ACT",
                schema: "organizationcore",
                table: "team_memberships",
                columns: new[] { "tenant_id", "team_id", "is_active" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "organizationcore",
                table: "team_memberships"
            );

            migrationBuilder.DropIndex(
                name: "IX_ORG_TM_TEN_TM_ACT",
                schema: "organizationcore",
                table: "team_memberships"
            );
        }
    }
}
