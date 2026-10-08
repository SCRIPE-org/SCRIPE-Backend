using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the CorrectCustomFieldScopeSemantics type.
    /// </summary>
    public partial class CorrectCustomFieldScopeSemantics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1/3 — Repair only ILLEGAL tenant-owned rows. The TENANT_ID predicate is the
            // preservation boundary: no null-tenant (platform-owned) row is touched, so
            // Global rows stay Global and PlatformOnly rows stay PlatformOnly.
            // NOTE: Oracle migration application can be partially applied on failure;
            // inspect history/default/constraint before retrying after any error.
            migrationBuilder.Sql(
                @"UPDATE ""CUSTOM_FIELDS""
                  SET ""IS_GLOBALLY_AVAILABLE"" = 0
                  WHERE ""TENANT_ID"" IS NOT NULL AND ""IS_GLOBALLY_AVAILABLE"" <> 0");

            // 2/3 — Fail-closed database default.
            migrationBuilder.AlterColumn<bool>(
                name: "IS_GLOBALLY_AVAILABLE",
                table: "CUSTOM_FIELDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "NUMBER(1)",
                oldDefaultValue: true);

            // 3/3 — Final guard: rejects any future tenant-owned global row.
            migrationBuilder.AddCheckConstraint(
                name: "CK_CUSTOM_FIELDS_TENANT_SCOPE",
                table: "CUSTOM_FIELDS",
                sql: "\"TENANT_ID\" IS NULL OR \"IS_GLOBALLY_AVAILABLE\" = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Deliberate partial Down: rollback of the data repair and of the fail-closed
            // default is UNSUPPORTED — restoring either would reopen the tenant/global
            // corruption this migration closes, and an old binary running against the
            // relaxed schema could recreate illegal rows. Remediation is by forward
            // migration only; keep definition writes fenced if this Down is ever applied.
            migrationBuilder.DropCheckConstraint(
                name: "CK_CUSTOM_FIELDS_TENANT_SCOPE",
                table: "CUSTOM_FIELDS");
        }
    }
}
