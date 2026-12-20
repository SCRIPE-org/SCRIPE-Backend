using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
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
                table: "TeamMemberships",
                columns: new[] { "TenantId", "AdminId", "IsActive" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ORG_TM_TEN_TM_ACT",
                schema: "organizationcore",
                table: "TeamMemberships",
                columns: new[] { "TenantId", "TeamId", "IsActive" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ORG_TM_TEN_ADM_ACT",
                schema: "organizationcore",
                table: "TeamMemberships"
            );

            migrationBuilder.DropIndex(
                name: "IX_ORG_TM_TEN_TM_ACT",
                schema: "organizationcore",
                table: "TeamMemberships"
            );
        }
    }
}
