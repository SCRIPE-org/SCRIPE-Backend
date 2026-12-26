using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RenameComplianceDsrAdminIdsToUserIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "assigned_to_admin_id",
                schema: "compliance",
                table: "data_subject_requests",
                newName: "assigned_to_user_id"
            );

            migrationBuilder.RenameColumn(
                name: "changed_by_admin_id",
                schema: "compliance",
                table: "dsr_status_histories",
                newName: "changed_by_user_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "assigned_to_user_id",
                schema: "compliance",
                table: "data_subject_requests",
                newName: "assigned_to_admin_id"
            );

            migrationBuilder.RenameColumn(
                name: "changed_by_user_id",
                schema: "compliance",
                table: "dsr_status_histories",
                newName: "changed_by_admin_id"
            );
        }
    }
}
