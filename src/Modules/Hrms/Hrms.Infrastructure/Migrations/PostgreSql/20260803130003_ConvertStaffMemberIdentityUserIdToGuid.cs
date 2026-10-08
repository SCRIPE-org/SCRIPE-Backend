using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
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
            // F-18 fold-in: null out anything that isn't a syntactically well-formed GUID
            // string before the type-changing ALTER, so it can never fail on bad data (no
            // handler ever validated this field before this change).
            migrationBuilder.Sql(
                "UPDATE \"StaffMembers\" SET identity_user_id = NULL " +
                "WHERE identity_user_id IS NOT NULL " +
                "AND identity_user_id !~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$';");

            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" ALTER COLUMN identity_user_id TYPE uuid USING identity_user_id::uuid;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" ALTER COLUMN identity_user_id TYPE text;");
        }
    }
}
