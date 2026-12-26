using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RenameComplianceDsrAdminIdsToUserIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ASSIGNED_TO_ADMIN_ID",
                schema: "COMPLIANCE",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "ASSIGNED_TO_USER_ID"
            );

            migrationBuilder.RenameColumn(
                name: "CHANGED_BY_ADMIN_ID",
                schema: "COMPLIANCE",
                table: "DSR_STATUS_HISTORIES",
                newName: "CHANGED_BY_USER_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ASSIGNED_TO_USER_ID",
                schema: "COMPLIANCE",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "ASSIGNED_TO_ADMIN_ID"
            );

            migrationBuilder.RenameColumn(
                name: "CHANGED_BY_USER_ID",
                schema: "COMPLIANCE",
                table: "DSR_STATUS_HISTORIES",
                newName: "CHANGED_BY_ADMIN_ID"
            );
        }
    }
}
