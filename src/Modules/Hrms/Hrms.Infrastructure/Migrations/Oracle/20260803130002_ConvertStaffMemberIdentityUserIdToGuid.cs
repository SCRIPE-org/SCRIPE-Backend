using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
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
            // F-18 fold-in: Oracle cannot MODIFY a CLOB column directly to RAW(16) --
            // Oracle only allows a column's datatype to change via MODIFY when the
            // column is entirely NULL, and CLOB-to-RAW is not one of the "compatible"
            // conversions Oracle permits even then -- so this uses the standard
            // add/populate/drop/rename column-rebuild dance instead of a plain
            // AlterColumn. Only values that are syntactically well-formed GUID strings
            // are converted; anything else is left NULL in the new column rather than
            // risk a bad conversion (no handler ever validated this field before this
            // change, so it cannot be assumed every existing value parses).
            //
            // The hex-group reordering below mirrors the standard .NET Guid <-> Oracle
            // RAW(16) byte layout used by ODP.NET-based EF providers: Data1 (4 bytes),
            // Data2 (2 bytes) and Data3 (2 bytes) are stored byte-reversed relative to
            // the canonical "8-4-4-4-12" string form, while Data4 (8 bytes) is stored
            // as-is -- the same convention this project's Oracle provider already
            // relies on for every other Guid-typed column (see
            // DatabaseConventions.ApplyGuidConversion, which maps Guid/Guid? to RAW(16)
            // for every entity).
            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" ADD (\"IDENTITYUSERID_NEW\" RAW(16));");

            migrationBuilder.Sql(
                "UPDATE \"StaffMembers\" SET \"IDENTITYUSERID_NEW\" = HEXTORAW(" +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 7, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 5, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 3, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 1, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 11, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 9, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 15, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 13, 2) || " +
                "SUBSTR(REPLACE(\"IDENTITYUSERID\", '-', ''), 17, 16)) " +
                "WHERE \"IDENTITYUSERID\" IS NOT NULL " +
                "AND REGEXP_LIKE(\"IDENTITYUSERID\", '^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$');");

            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" DROP COLUMN \"IDENTITYUSERID\";");

            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" RENAME COLUMN \"IDENTITYUSERID_NEW\" TO \"IDENTITYUSERID\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Inverse of Up(): rebuild a CLOB column holding the canonical dashed GUID
            // string, re-applying the same byte-group reversal (it is its own inverse)
            // to undo the RAW(16) storage layout, then re-inserting the string's dashes.
            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" ADD (\"IDENTITYUSERID_OLD\" CLOB);");

            migrationBuilder.Sql(
                "UPDATE \"StaffMembers\" SET \"IDENTITYUSERID_OLD\" = " +
                "SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 7, 2) || SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 5, 2) || " +
                "SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 3, 2) || SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 1, 2) || '-' || " +
                "SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 11, 2) || SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 9, 2) || '-' || " +
                "SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 15, 2) || SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 13, 2) || '-' || " +
                "SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 17, 4) || '-' || " +
                "SUBSTR(RAWTOHEX(\"IDENTITYUSERID\"), 21, 12) " +
                "WHERE \"IDENTITYUSERID\" IS NOT NULL;");

            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" DROP COLUMN \"IDENTITYUSERID\";");

            migrationBuilder.Sql(
                "ALTER TABLE \"StaffMembers\" RENAME COLUMN \"IDENTITYUSERID_OLD\" TO \"IDENTITYUSERID\";");
        }
    }
}
