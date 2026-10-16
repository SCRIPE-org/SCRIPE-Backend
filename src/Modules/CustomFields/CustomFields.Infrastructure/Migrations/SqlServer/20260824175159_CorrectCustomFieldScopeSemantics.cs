using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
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
            // 1/3 — Repair only ILLEGAL tenant-owned rows. The TenantId predicate is the
            // preservation boundary: no null-tenant (platform-owned) row is touched, so
            // Global rows stay Global and PlatformOnly rows stay PlatformOnly.
            migrationBuilder.Sql(
                @"UPDATE [CustomFields]
                  SET [IsGloballyAvailable] = 0
                  WHERE [TenantId] IS NOT NULL AND [IsGloballyAvailable] <> 0;");

            // 2/3 — Fail-closed database default.
            migrationBuilder.AlterColumn<bool>(
                name: "IsGloballyAvailable",
                table: "CustomFields",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldDefaultValue: true);

            // 3/3 — Final guard: rejects any future tenant-owned global row.
            migrationBuilder.AddCheckConstraint(
                name: "CK_CustomFields_TenantScope",
                table: "CustomFields",
                sql: "[TenantId] IS NULL OR [IsGloballyAvailable] = 0");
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
                name: "CK_CustomFields_TenantScope",
                table: "CustomFields");
        }
    }
}
