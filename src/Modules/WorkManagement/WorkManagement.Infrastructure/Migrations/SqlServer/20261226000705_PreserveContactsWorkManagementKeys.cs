using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkManagement.Infrastructure.Migrations.SqlServer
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
            $"({column} COLLATE Latin1_General_100_BIN2 = N'{key}' AND DATALENGTH({column}) = DATALENGTH(N'{key}'))";

        private static void Move(MigrationBuilder migrationBuilder, bool reverse)
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This key migration requires SqlServer.");
            }

            var checks = new System.Text.StringBuilder();
            var updates = new System.Text.StringBuilder();
            foreach (var (oldKey, newKey) in EntityKeyMap)
            {
                var src = reverse ? newKey : oldKey;
                var dst = reverse ? oldKey : newKey;
                checks.AppendLine(
                    $"IF EXISTS (SELECT 1 FROM [workmanagement].[WorkItems] WHERE LOWER(TRIM(@ws FROM [OwnerEntityTypeKey]) COLLATE Latin1_General_100_BIN2) = LOWER(N'{dst}' COLLATE Latin1_General_100_BIN2) OR (LOWER(TRIM(@ws FROM [OwnerEntityTypeKey]) COLLATE Latin1_General_100_BIN2) = LOWER(N'{src}' COLLATE Latin1_General_100_BIN2) AND NOT {Exact("[OwnerEntityTypeKey]", src)}) OR ({Exact("[OwnerEntityTypeKey]", src)} AND [OwnerEntityId] IS NULL)) THROW 51002, 'Occupied destination or invalid source in workmanagement.WorkItems ({src})', 1;"
                );
                updates.AppendLine(
                    $"UPDATE [workmanagement].[WorkItems] SET [OwnerEntityTypeKey] = N'{dst}' WHERE {Exact("[OwnerEntityTypeKey]", src)};"
                );
            }

            migrationBuilder.Sql(
                $"""
                IF @@TRANCOUNT = 0 THROW 51000, 'Key migration requires an active transaction', 1;
                DECLARE @ws nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @locked int;
                SELECT TOP (1) @locked = 1 FROM [workmanagement].[WorkItems] WITH (TABLOCKX, HOLDLOCK);
                IF COALESCE(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                   OR EXISTS (
                       SELECT 1 FROM sys.security_predicates p
                       INNER JOIN sys.security_policies s ON s.object_id = p.object_id
                       WHERE (s.is_enabled = 1 OR s.is_schema_bound = 1)
                         AND p.target_object_id = OBJECT_ID(N'[workmanagement].[WorkItems]')
                   )
                    THROW 51001, 'WorkManagement key migration requires complete row visibility', 1;
                {checks}
                {updates}
                """
            );
        }
    }
}
