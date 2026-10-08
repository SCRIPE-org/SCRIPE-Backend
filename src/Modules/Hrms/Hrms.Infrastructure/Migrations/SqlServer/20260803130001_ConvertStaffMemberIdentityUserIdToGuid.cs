using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the ConvertStaffMemberIdentityUserIdToGuid type.
    /// </summary>
    public partial class ConvertStaffMemberIdentityUserIdToGuid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // F-18 fold-in: IdentityUserId was never validated on write before this
            // change (no handler ever parsed/checked it), so this converts defensively
            // rather than assuming every existing value is a well-formed GUID -- anything
            // that isn't is nulled out first so the type-changing ALTER below can never
            // fail on bad data.
            migrationBuilder.Sql(
                "UPDATE [StaffMembers] SET [IdentityUserId] = NULL " +
                "WHERE [IdentityUserId] IS NOT NULL AND TRY_CONVERT(uniqueidentifier, [IdentityUserId]) IS NULL;");

            migrationBuilder.AlterColumn<Guid>(
                name: "IdentityUserId",
                table: "StaffMembers",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "IdentityUserId",
                table: "StaffMembers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }
    }
}
