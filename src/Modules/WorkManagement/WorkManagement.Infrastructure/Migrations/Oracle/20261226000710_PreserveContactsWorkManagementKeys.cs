using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkManagement.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveContactsWorkManagementKeys : Migration
    {
        private static readonly (string OldKey, string NewKey)[] EntityKeyMap =
        [
            ("party.party", "contacts.contact"),
            ("party.person", "contacts.person"),
            ("party.organization", "contacts.organization"),
            ("party.role", "contacts.role"),
            ("party.relationship", "contacts.relationship"),
            ("party.contact-point", "contacts.contact-point"),
            ("party.merge-candidate", "contacts.merge-candidate"),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => Move(migrationBuilder, reverse: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => Move(migrationBuilder, reverse: true);

        private static string Exact(string column, string key) =>
            $"NLSSORT({column}, 'NLS_SORT=BINARY') = NLSSORT('{key}', 'NLS_SORT=BINARY')";

        private static void Move(MigrationBuilder migrationBuilder, bool reverse)
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This key migration requires Oracle.");
            }

            var checks = new System.Text.StringBuilder();
            var updates = new System.Text.StringBuilder();
            foreach (var (oldKey, newKey) in EntityKeyMap)
            {
                var src = reverse ? newKey : oldKey;
                var dst = reverse ? oldKey : newKey;
                checks.AppendLine(
                    $"SELECT COUNT(*) INTO conflicts FROM \"WORKMANAGEMENT\".\"WORK_ITEMS\" WHERE LOWER(REGEXP_REPLACE(\"OWNER_ENTITY_TYPE_KEY\", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{dst}') OR (LOWER(REGEXP_REPLACE(\"OWNER_ENTITY_TYPE_KEY\", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{src}') AND NOT ({Exact("\"OWNER_ENTITY_TYPE_KEY\"", src)})) OR ({Exact("\"OWNER_ENTITY_TYPE_KEY\"", src)} AND \"OWNER_ENTITY_ID\" IS NULL); IF conflicts > 0 THEN RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in WORKMANAGEMENT.WORK_ITEMS ({src})'); END IF;"
                );
                updates.AppendLine(
                    $"UPDATE \"WORKMANAGEMENT\".\"WORK_ITEMS\" SET \"OWNER_ENTITY_TYPE_KEY\" = '{dst}' WHERE {Exact("\"OWNER_ENTITY_TYPE_KEY\"", src)};"
                );
            }

            migrationBuilder.Sql(
                $"""
                DECLARE
                    session_checks NUMBER;
                    conflicts NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO session_checks FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP', 'NLS_SORT') AND VALUE = 'BINARY';
                    IF session_checks <> 2 THEN
                        RAISE_APPLICATION_ERROR(-20009, 'Binary comparisons required for exact migration keys');
                    END IF;
                    SELECT COUNT(*) INTO session_checks FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'WORKMANAGEMENT' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;
                    LOCK TABLE "WORKMANAGEMENT"."WORK_ITEMS" IN EXCLUSIVE MODE;
                    SELECT COUNT(*) INTO conflicts FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'WORKMANAGEMENT' AND OBJECT_NAME = 'WORK_ITEMS'
                      AND NOT EXISTS (SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY');
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'WorkManagement key migration requires complete row visibility');
                    END IF;
                    {checks}
                    {updates}
                END;
                """
            );
        }
    }
}
