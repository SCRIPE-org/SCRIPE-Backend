using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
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
            // 1/3 — Repair only ILLEGAL tenant-owned rows. The tenant_id predicate is the
            // preservation boundary: no null-tenant (platform-owned) row is touched, so
            // Global rows stay Global and PlatformOnly rows stay PlatformOnly.
            migrationBuilder.Sql(
                @"UPDATE ""custom_fields""
                  SET ""is_globally_available"" = FALSE
                  WHERE ""tenant_id"" IS NOT NULL AND ""is_globally_available"" IS TRUE;");

            // 2/3 — Fail-closed database default.
            migrationBuilder.AlterColumn<bool>(
                name: "is_globally_available",
                table: "custom_fields",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldDefaultValue: true);

            // 3/3 — Final guard: rejects any future tenant-owned global row.
            migrationBuilder.AddCheckConstraint(
                name: "CK_custom_fields_tenant_scope",
                table: "custom_fields",
                sql: "\"tenant_id\" IS NULL OR \"is_globally_available\" = FALSE");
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
                name: "CK_custom_fields_tenant_scope",
                table: "custom_fields");
        }
    }
}
