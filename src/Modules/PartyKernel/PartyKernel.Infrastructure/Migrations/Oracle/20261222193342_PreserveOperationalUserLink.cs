using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            GuardNoPartyKernelVpdPolicies(migrationBuilder);
            migrationBuilder.RenameColumn(
                name: "LINKED_ADMIN_ID",
                schema: "PARTYKERNEL",
                table: "PARTIES",
                newName: "LINKED_USER_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            GuardNoPartyKernelVpdPolicies(migrationBuilder);
            migrationBuilder.RenameColumn(
                name: "LINKED_USER_ID",
                schema: "PARTYKERNEL",
                table: "PARTIES",
                newName: "LINKED_ADMIN_ID"
            );
        }

        private static void GuardNoPartyKernelVpdPolicies(MigrationBuilder migrationBuilder)
        {
            // Check ALL_POLICIES directly (avoiding cross-schema function-text inspection fail-open when VPD functions
            // are owned by another schema without SELECT ANY DICTIONARY / DEBUG).
            migrationBuilder.Sql(
                $"""
                DECLARE
                    v_policies NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO v_policies
                    FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'PARTYKERNEL'
                      AND OBJECT_NAME = 'PARTIES'
                      AND POLICY_NAME LIKE 'RLS\_P%' ESCAPE '\';
                    IF v_policies > 0 THEN
                        RAISE_APPLICATION_ERROR(-20116, 'Remove all PartyKernel VPD policies on PARTIES (including disabled policies) via scripe db rls apply -m PartyKernel --mode off before running PreserveOperationalUserLink, then re-apply --mode enforce.');
                    END IF;
                END;
                """
            );
        }
    }
}
