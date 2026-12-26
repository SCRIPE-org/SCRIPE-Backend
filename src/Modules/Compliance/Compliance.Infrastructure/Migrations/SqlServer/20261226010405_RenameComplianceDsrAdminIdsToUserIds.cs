using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RenameComplianceDsrAdminIdsToUserIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AssignedToAdminId",
                schema: "compliance",
                table: "DataSubjectRequests",
                newName: "AssignedToUserId"
            );

            migrationBuilder.RenameColumn(
                name: "ChangedByAdminId",
                schema: "compliance",
                table: "DsrStatusHistories",
                newName: "ChangedByUserId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AssignedToUserId",
                schema: "compliance",
                table: "DataSubjectRequests",
                newName: "AssignedToAdminId"
            );

            migrationBuilder.RenameColumn(
                name: "ChangedByUserId",
                schema: "compliance",
                table: "DsrStatusHistories",
                newName: "ChangedByAdminId"
            );
        }
    }
}
