using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_parent_schedulabl~",
                table: "SchedulableResources");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SchedulableResources",
                table: "SchedulableResources");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                newName: "schedulable_resources");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_tenant_id",
                table: "schedulable_resources",
                newName: "IX_schedulable_resources_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_parent_schedulable_resource_id",
                table: "schedulable_resources",
                newName: "IX_schedulable_resources_parent_schedulable_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_facility_resource_profile_id",
                table: "schedulable_resources",
                newName: "IX_schedulable_resources_facility_resource_profile_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_schedulable_resources",
                table: "schedulable_resources",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_schedulable_resources_schedulable_resources_parent_schedula~",
                table: "schedulable_resources",
                column: "parent_schedulable_resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_schedulable_resources_schedulable_resources_parent_schedula~",
                table: "schedulable_resources");

            migrationBuilder.DropPrimaryKey(
                name: "PK_schedulable_resources",
                table: "schedulable_resources");

            migrationBuilder.RenameTable(
                name: "schedulable_resources",
                newName: "SchedulableResources");

            migrationBuilder.RenameIndex(
                name: "IX_schedulable_resources_tenant_id",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_schedulable_resources_parent_schedulable_resource_id",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_parent_schedulable_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_schedulable_resources_facility_resource_profile_id",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_facility_resource_profile_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SchedulableResources",
                table: "SchedulableResources",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_parent_schedulabl~",
                table: "SchedulableResources",
                column: "parent_schedulable_resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
