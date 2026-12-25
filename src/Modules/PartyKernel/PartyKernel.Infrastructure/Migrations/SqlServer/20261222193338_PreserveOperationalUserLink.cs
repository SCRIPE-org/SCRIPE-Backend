using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            GuardNoActivePartyKernelSchemaBinding(migrationBuilder, "LinkedAdminId");
            migrationBuilder.RenameColumn(
                name: "LinkedAdminId",
                schema: "partykernel",
                table: "Parties",
                newName: "LinkedUserId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            GuardNoActivePartyKernelSchemaBinding(migrationBuilder, "LinkedUserId");
            migrationBuilder.RenameColumn(
                name: "LinkedUserId",
                schema: "partykernel",
                table: "Parties",
                newName: "LinkedAdminId"
            );
        }

        private static void GuardNoActivePartyKernelSchemaBinding(
            MigrationBuilder migrationBuilder,
            string sourceColumn
        )
        {
            // Fail closed if any enabled or SCHEMABINDING security policy (incl. STATE = OFF) or [rls] TVF
            // still references [partykernel].[Parties] (or the renamed column), avoiding SQL Server Error 15336.
            migrationBuilder.Sql(
                $"""
                IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                    THROW 51112, 'PartyKernel operational user link migration requires VIEW DEFINITION metadata visibility.', 1;
                IF EXISTS (
                    SELECT 1
                    FROM sys.security_predicates AS p
                    INNER JOIN sys.security_policies AS s ON s.object_id = p.object_id
                    WHERE (s.is_enabled = 1 OR s.is_schema_bound = 1)
                      AND p.target_object_id = OBJECT_ID(N'[partykernel].[Parties]')
                )
                OR (
                    SCHEMA_ID(N'rls') IS NOT NULL
                    AND EXISTS (
                        SELECT 1
                        FROM sys.objects AS o
                        INNER JOIN sys.sql_expression_dependencies AS d ON d.referencing_id = o.object_id
                        WHERE o.schema_id = SCHEMA_ID(N'rls')
                          AND o.type = N'IF'
                          AND d.is_schema_bound_reference = 1
                          AND d.referenced_id = OBJECT_ID(N'[partykernel].[Parties]')
                          AND (
                              d.referenced_minor_id = 0
                              OR d.referenced_minor_id = COLUMNPROPERTY(OBJECT_ID(N'[partykernel].[Parties]'), N'{sourceColumn}', 'ColumnId')
                          )
                    )
                )
                    THROW 51113, 'Disable and remove [rls].[RlsPolicy_PartyKernel] and its SCHEMABINDING TVFs via scripe db rls apply -m PartyKernel --mode off before running PreserveOperationalUserLink, then re-apply --mode enforce.', 1;
                """
            );
        }
    }
}
