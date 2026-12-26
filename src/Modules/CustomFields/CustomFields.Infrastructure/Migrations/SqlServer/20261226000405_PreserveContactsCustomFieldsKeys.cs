using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveContactsCustomFieldsKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "PartyKernel", "Contacts", reverse: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "Contacts", "PartyKernel", reverse: true);

        private static string Exact(string column, string valueExpr) =>
            $"({column} COLLATE Latin1_General_100_BIN2 = {valueExpr} AND DATALENGTH({column}) = DATALENGTH({valueExpr}))";

        private static string Reserved(string column, string srcExpr, string dstExpr)
        {
            var normalized =
                $"LOWER(TRIM(@whitespace FROM {column}) COLLATE Latin1_General_100_BIN2)";
            return $"({normalized} = LOWER({dstExpr} COLLATE Latin1_General_100_BIN2) OR "
                + $"({normalized} = LOWER({srcExpr} COLLATE Latin1_General_100_BIN2) AND NOT {Exact(column, srcExpr)}))";
        }

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceModule,
            string targetModule,
            bool reverse
        )
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This key migration requires SqlServer.");
            }

            var valuesSql = reverse
                ? """
                  (N'contacts.contact', N'party.party', N'contacts', N'parties'),
                  (N'contacts.person', N'party.person', N'person-profiles', N'party-people'),
                  (N'contacts.organization', N'party.organization', N'organization-profiles', N'party-organizations'),
                  (N'contacts.role', N'party.role', N'contact-roles', N'party-roles'),
                  (N'contacts.relationship', N'party.relationship', N'contact-relationships', N'party-relationships'),
                  (N'contacts.contact-point', N'party.contact-point', N'contact-points', N'contact-points'),
                  (N'contacts.merge-candidate', N'party.merge-candidate', N'merge-candidates', N'merge-candidates')
                  """
                : """
                  (N'party.party', N'contacts.contact', N'parties', N'contacts'),
                  (N'party.person', N'contacts.person', N'party-people', N'person-profiles'),
                  (N'party.organization', N'contacts.organization', N'party-organizations', N'organization-profiles'),
                  (N'party.role', N'contacts.role', N'party-roles', N'contact-roles'),
                  (N'party.relationship', N'contacts.relationship', N'party-relationships', N'contact-relationships'),
                  (N'party.contact-point', N'contacts.contact-point', N'contact-points', N'contact-points'),
                  (N'party.merge-candidate', N'contacts.merge-candidate', N'merge-candidates', N'merge-candidates')
                  """;

            migrationBuilder.Sql(
                $"""
                IF @@TRANCOUNT = 0 THROW 51000, 'Key migration requires an active transaction', 1;
                DECLARE @whitespace nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @locked int;
                SELECT TOP (1) @locked = 1 FROM [customfields].[CustomFields] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[CustomFieldValues] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[EntityFieldValues] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[ExtensibleEntityTypes] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[FieldDefinitions] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[FieldGroups] WITH (TABLOCKX, HOLDLOCK);
                IF COALESCE(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                   OR EXISTS (
                       SELECT 1 FROM sys.security_predicates AS predicateInfo
                       INNER JOIN sys.security_policies AS policyInfo ON policyInfo.object_id = predicateInfo.object_id
                       WHERE (policyInfo.is_enabled = 1 OR policyInfo.is_schema_bound = 1) AND predicateInfo.target_object_id IN (
                           OBJECT_ID(N'[customfields].[CustomFields]'),
                           OBJECT_ID(N'[customfields].[CustomFieldValues]'),
                           OBJECT_ID(N'[customfields].[EntityFieldValues]'),
                           OBJECT_ID(N'[customfields].[ExtensibleEntityTypes]'),
                           OBJECT_ID(N'[customfields].[FieldDefinitions]'),
                           OBJECT_ID(N'[customfields].[FieldGroups]')
                       )
                   )
                    THROW 51001, 'CustomFields key migration requires complete row visibility', 1;

                DECLARE @map TABLE (
                    src nvarchar(128) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                    dst nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL,
                    oldRes nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL,
                    newRes nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL
                );
                INSERT INTO @map (src, dst, oldRes, newRes) VALUES
                {valuesSql};

                IF EXISTS (
                    SELECT 1 FROM [customfields].[CustomFields] t
                    CROSS JOIN @map m
                    WHERE {Reserved("t.[EntityTypeKey]", "m.src", "m.dst")}
                       OR {Reserved("t.[ReferenceTargetEntityTypeKey]", "m.src", "m.dst")}
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.CustomFields', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[CustomFieldValues] t
                    CROSS JOIN @map m
                    WHERE {Reserved("t.[EntityTypeKey]", "m.src", "m.dst")}
                       OR {Reserved("t.[ValueTargetEntityTypeKey]", "m.src", "m.dst")}
                       OR ({Exact("t.[EntityTypeKey]", "m.src")} AND t.[OwnerEntityId] IS NULL)
                       OR ({Exact("t.[ValueTargetEntityTypeKey]", "m.src")} AND t.[ValueTargetEntityId] IS NULL)
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.CustomFieldValues', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[EntityFieldValues] t
                    CROSS JOIN @map m
                    WHERE {Reserved("t.[EntityTypeKey]", "m.src", "m.dst")}
                       OR {Reserved("t.[ValueTargetEntityTypeKey]", "m.src", "m.dst")}
                       OR ({Exact("t.[EntityTypeKey]", "m.src")} AND t.[OwnerEntityId] IS NULL)
                       OR ({Exact("t.[ValueTargetEntityTypeKey]", "m.src")} AND t.[ValueTargetEntityId] IS NULL)
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.EntityFieldValues', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[ExtensibleEntityTypes] t
                    CROSS JOIN @map m
                    WHERE {Reserved("t.[Key]", "m.src", "m.dst")}
                       OR ({Exact("t.[Key]", "m.src")} AND (
                           t.[OwningModule] IS NULL OR NOT {Exact("t.[OwningModule]", $"N'{sourceModule}'")}
                           OR t.[PermissionResource] IS NULL OR NOT {Exact("t.[PermissionResource]", "m.oldRes")}
                       ))
                       OR ({Exact("t.[PermissionResource]", "m.oldRes")} AND (t.[Key] IS NULL OR NOT {Exact("t.[Key]", "m.src")}))
                       OR (m.oldRes <> m.newRes AND {Reserved("t.[PermissionResource]", "m.oldRes", "m.newRes")})
                       OR (m.oldRes = m.newRes
                           AND LOWER(TRIM(@whitespace FROM t.[PermissionResource]) COLLATE Latin1_General_100_BIN2) = LOWER(m.oldRes COLLATE Latin1_General_100_BIN2)
                           AND NOT {Exact("t.[PermissionResource]", "m.oldRes")})
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.ExtensibleEntityTypes', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[ExtensibleEntityTypes] t
                    WHERE LOWER(TRIM(@whitespace FROM t.[OwningModule]) COLLATE Latin1_General_100_BIN2) = LOWER(N'{targetModule}' COLLATE Latin1_General_100_BIN2)
                       OR (LOWER(TRIM(@whitespace FROM t.[OwningModule]) COLLATE Latin1_General_100_BIN2) = LOWER(N'{sourceModule}' COLLATE Latin1_General_100_BIN2)
                           AND NOT {Exact("t.[OwningModule]", $"N'{sourceModule}'")})
                       OR ({Exact("t.[OwningModule]", $"N'{sourceModule}'")} AND NOT EXISTS (
                           SELECT 1 FROM @map m WHERE {Exact("t.[Key]", "m.src")}
                       ))
                )
                    THROW 51002, 'Occupied target OwningModule or unmapped entity in customfields.ExtensibleEntityTypes', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[FieldDefinitions] t
                    CROSS JOIN @map m
                    WHERE {Reserved("t.[EntityTypeKey]", "m.src", "m.dst")}
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.FieldDefinitions', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[FieldGroups] t
                    CROSS JOIN @map m
                    WHERE {Reserved("t.[EntityTypeKey]", "m.src", "m.dst")}
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.FieldGroups', 1;

                UPDATE t
                SET [EntityTypeKey] = COALESCE(m1.dst, t.[EntityTypeKey]),
                    [ReferenceTargetEntityTypeKey] = COALESCE(m2.dst, t.[ReferenceTargetEntityTypeKey])
                FROM [customfields].[CustomFields] t
                LEFT JOIN @map m1 ON {Exact("t.[EntityTypeKey]", "m1.src")}
                LEFT JOIN @map m2 ON {Exact("t.[ReferenceTargetEntityTypeKey]", "m2.src")}
                WHERE m1.src IS NOT NULL OR m2.src IS NOT NULL;

                UPDATE t
                SET [EntityTypeKey] = COALESCE(m1.dst, t.[EntityTypeKey]),
                    [ValueTargetEntityTypeKey] = COALESCE(m2.dst, t.[ValueTargetEntityTypeKey])
                FROM [customfields].[CustomFieldValues] t
                LEFT JOIN @map m1 ON {Exact("t.[EntityTypeKey]", "m1.src")}
                LEFT JOIN @map m2 ON {Exact("t.[ValueTargetEntityTypeKey]", "m2.src")}
                WHERE m1.src IS NOT NULL OR m2.src IS NOT NULL;

                UPDATE t
                SET [EntityTypeKey] = COALESCE(m1.dst, t.[EntityTypeKey]),
                    [ValueTargetEntityTypeKey] = COALESCE(m2.dst, t.[ValueTargetEntityTypeKey])
                FROM [customfields].[EntityFieldValues] t
                LEFT JOIN @map m1 ON {Exact("t.[EntityTypeKey]", "m1.src")}
                LEFT JOIN @map m2 ON {Exact("t.[ValueTargetEntityTypeKey]", "m2.src")}
                WHERE m1.src IS NOT NULL OR m2.src IS NOT NULL;

                UPDATE t
                SET [Key] = m.dst,
                    [OwningModule] = N'{targetModule}',
                    [PermissionResource] = m.newRes
                FROM [customfields].[ExtensibleEntityTypes] t
                INNER JOIN @map m ON {Exact("t.[Key]", "m.src")} AND {Exact("t.[PermissionResource]", "m.oldRes")}
                WHERE {Exact("t.[OwningModule]", $"N'{sourceModule}'")};

                UPDATE t
                SET [EntityTypeKey] = m.dst
                FROM [customfields].[FieldDefinitions] t
                INNER JOIN @map m ON {Exact("t.[EntityTypeKey]", "m.src")};

                UPDATE t
                SET [EntityTypeKey] = m.dst
                FROM [customfields].[FieldGroups] t
                INNER JOIN @map m ON {Exact("t.[EntityTypeKey]", "m.src")};
                """
            );
        }
    }
}
